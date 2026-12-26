namespace Nmf.Client;

/// <summary>What the shop is doing; the same values as in Shop.swift.</summary>
public enum ShopState { Asking, Ready, Unavailable, Working, WaitingForLeave, Failed, NothingBought }

/// <summary>The words of the support page (spec 2026-12-26-tips-design §1).</summary>
public static class SupportText
{
    public static string Pitch(string language) => language == "fi"
        ? "Koko peli on ilmainen. Mikä tahansa tippi avaa kaikki asut sekä omat nimet ja kasvot miehillesi. Etua taistelussa ne eivät anna."
        : "The whole game is free. Any tip opens all the outfits, and names and faces of your own for your men. They give no advantage in battle.";

    /// <summary>In place of the pitch once a tip has been given.</summary>
    public static string Dress(string language) => language == "fi"
        ? "Valitse, missä asussa miehesi lähtevät taisteluun. Asu vaihtaa vain ulkonäön."
        : "Choose what your men wear to battle. An outfit changes only how they look.";

    public static string Thanks(string language) => language == "fi" ? "Kiitos tuestasi!" : "Thank you for your support!";

    public static string TipName(int tip, string language) => (tip, language == "fi") switch
    {
        (0, true) => "Pieni tippi",
        (0, false) => "A small tip",
        (1, true) => "Reilu tippi",
        (1, false) => "A good tip",
        (_, true) => "Suuri tippi",
        _ => "A big tip",
    };

    /// <summary>What the shop has to say; empty when there is nothing.</summary>
    public static string State(ShopState state, string language) => (state, language == "fi") switch
    {
        (ShopState.Asking, true) => "Haetaan hintoja…",
        (ShopState.Asking, false) => "Asking for the prices…",
        (ShopState.Unavailable, true) => "Kauppaan ei saada yhteyttä. Yritä myöhemmin uudelleen.",
        (ShopState.Unavailable, false) => "The store cannot be reached. Try again later.",
        (ShopState.Working, true) => "Odotetaan kauppaa…",
        (ShopState.Working, false) => "Waiting for the store…",
        (ShopState.WaitingForLeave, true) => "Osto odottaa hyväksyntää.",
        (ShopState.WaitingForLeave, false) => "The purchase is waiting for approval.",
        (ShopState.Failed, true) => "Osto ei onnistunut. Yritä uudelleen.",
        (ShopState.Failed, false) => "The purchase did not go through. Try again.",
        (ShopState.NothingBought, true) => "Tällä Apple-tilillä ei ole palautettavia ostoja.",
        (ShopState.NothingBought, false) => "This Apple account has no purchases to restore.",
        _ => "",
    };

    /// <summary>Under the report of the first victory, once.</summary>
    public static string Mention(string language) => language == "fi"
        ? "Koko peli on ilmainen. Jos pidät siitä, voit tukea sitä aloitussivulta."
        : "The whole game is free. If you like it, you can support it from the start page.";
}
