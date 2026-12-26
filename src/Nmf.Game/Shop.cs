using System;
using System.IO;
using System.Runtime.InteropServices;
using Godot;
using Nmf.Client;

namespace Nmf.Game;

/// <summary>
/// The tips (spec 2026-12-26-tips-design §1). The real shop (<c>src/Nmf.Shop</c>) is part of the main program on iPhone and iPad and a
/// library beside it on the Mac; the feature <c>shop</c> of the export preset turns it on. Other packages have none.
/// </summary>
public static class Shop
{
    public const int Tips = 3;

    private static Action<int> _buy = _ => { };
    private static Action _restore = () => { }, _ask = () => { };
    private static Func<int> _given = () => 0;
    private static Func<ShopState> _state = () => ShopState.Unavailable;
    private static Func<int, string> _price = _ => "";

    /// <summary>This package has a shop.</summary>
    public static bool Here { get; private set; }
    public static ShopState State => _state();
    public static bool Given(int tip) => (_given() >> tip & 1) != 0;
    public static bool Supporter => _given() != 0;
    /// <summary>As the store writes it; empty until it is known.</summary>
    public static string Price(int tip) => _price(tip);
    public static void Buy(int tip) => _buy(tip);
    public static void Restore() => _restore();
    /// <summary>Asks for the prices again if they did not come.</summary>
    public static void Ask() => _ask();

    /// <param name="trial">For pictures and checks, from the project only: a shop of cardboard that costs nothing. "given": something has been bought; "all": everything has.</param>
    public static void Open(string? trial)
    {
        if (Here)
            return;
        if (OS.HasFeature("shop"))
            Real();
        else if (trial is not null && OS.HasFeature("editor"))
        {
            int given = trial switch { "given" => 1, "all" => 7, _ => 0 };
            (_given, _state, _price, _buy, _restore, Here) = (() => given, () => ShopState.Ready, tip => new[] { "1,99 €", "4,99 €", "9,99 €" }[tip],
                tip => given |= 1 << tip, () => given |= 1, true);
        }
    }

    private static unsafe void Real()
    {
        try
        {
            IntPtr library = OS.HasFeature("ios") ? NativeLibrary.GetMainProgramHandle()
                : NativeLibrary.Load(Path.GetFullPath(Path.Combine(Path.GetDirectoryName(OS.GetExecutablePath())!, "..", "Frameworks", "libNmfShop.dylib")));
            IntPtr Find(string name) => NativeLibrary.GetExport(library, name);
            // Pointers to functions: on the iPhone no bridge can be made while the game runs.
            var state = (delegate* unmanaged[Cdecl]<int>)Find("nmf_shop_state");
            var given = (delegate* unmanaged[Cdecl]<int>)Find("nmf_shop_given");
            var buy = (delegate* unmanaged[Cdecl]<int, void>)Find("nmf_shop_buy");
            var restore = (delegate* unmanaged[Cdecl]<void>)Find("nmf_shop_restore");
            var ask = (delegate* unmanaged[Cdecl]<void>)Find("nmf_shop_ask");
            var price = (delegate* unmanaged[Cdecl]<int, byte*, int, void>)Find("nmf_shop_price");
            ((delegate* unmanaged[Cdecl]<void>)Find("nmf_shop_start"))();
            _state = () => (ShopState)state();
            _given = () => given();
            _price = tip =>
            {
                byte* text = stackalloc byte[64];
                price(tip, text, 64);
                return Marshal.PtrToStringUTF8((IntPtr)text) ?? "";
            };
            (_buy, _restore, _ask, Here) = (tip => buy(tip), () => restore(), () => ask(), true);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or BadImageFormatException)
        {
            GD.PushError($"[NMF] the shop does not open: {ex.Message}");
        }
    }
}
