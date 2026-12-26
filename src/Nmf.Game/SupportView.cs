using System;
using Godot;
using Nmf.Client;

namespace Nmf.Game;

/// <summary>Leaving a tip, and the thanks for it (spec 2026-12-26-tips-design §1–2).</summary>
public partial class SupportView : CanvasLayer
{
    public string Language { get; set; } = "en";
    /// <summary>The outfits on show, and the one the men have.</summary>
    public Texture2D Pictures { get; init; } = null!;
    public string Worn { get; set; } = Outfits.Grey;
    /// <summary>The men are to go to battle in this one.</summary>
    public Action<string> Dressed { get; set; } = _ => { };
    public Action MenPressed { get; set; } = () => { };
    public Action BackPressed { get; set; } = () => { };

    private readonly Button[] _tips = new Button[Shop.Tips];
    private Label _says = null!, _thanks = null!, _pitch = null!;
    private Button _men = null!, _restore = null!;
    private OutfitPicker _outfits = null!;

    public override void _Ready()
    {
        Layer = 10;
        bool fi = Language == "fi";
        Shop.Ask();
        var sheet = new Sheet
        {
            Behind = new Color(0.03f, 0.05f, 0.05f, 0.8f), Widest = 750, Heading = fi ? "Tue peliä" : "Support the game",
            CloseText = fi ? "Takaisin" : "Back", Closed = () => BackPressed(),
        };
        AddChild(sheet);
        _outfits = new OutfitPicker { Pictures = Pictures, Language = Language, Shown = Worn };
        _thanks = Sheet.Text(_outfits.Words, SupportText.Thanks(Language), 20);
        _pitch = Sheet.Text(_outfits.Words, "", 15);
        sheet.Body.AddChild(_outfits);
        _men = Ui.TouchButton(fi ? "Omat miehet: nimet ja kasvot" : "Your men: names and faces", () => MenPressed());
        Ui.Highlight(_men);
        sheet.Body.AddChild(_men);
        var row = Ui.Row();
        for (int i = 0; i < Shop.Tips; i++)
        {
            int tip = i;
            _tips[i] = Ui.TouchButton("", () => Shop.Buy(tip));
            _tips[i].CustomMinimumSize = new Vector2(96, 54);
            _tips[i].SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(_tips[i]);
        }
        row.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        sheet.Body.AddChild(row);
        _says = Sheet.Text(sheet.Body, "");
        _restore = Ui.TouchButton(fi ? "Palauta ostot" : "Restore purchases", Shop.Restore);
        sheet.Body.AddChild(_restore);
        Look();
    }

    public override void _Process(double delta) => Look();

    private void Look()
    {
        var state = Shop.State;
        for (int i = 0; i < _tips.Length; i++)
        {
            string price = Shop.Price(i);
            bool given = Shop.Given(i);
            _tips[i].Text = $"{SupportText.TipName(i, Language)}\n{(given ? Language == "fi" ? "annettu" : "given" : price.Length > 0 ? price : "–")}";
            _tips[i].Disabled = given || price.Length == 0 || state == ShopState.Working;
        }
        _restore.Disabled = state == ShopState.Working;
        _says.Text = SupportText.State(state, Language);
        _says.Visible = _says.Text.Length > 0;
        _thanks.Visible = _men.Visible = Shop.Supporter;
        _pitch.Text = Shop.Supporter ? SupportText.Dress(Language) : SupportText.Pitch(Language);
        // Before a tip they are only looked at; the one looked at when it comes is put on at once.
        if (_outfits.Shown != Worn && Outfits.MayWear(_outfits.Shown, Shop.Supporter))
            Dressed(Worn = _outfits.Shown);
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Keycode: Key.Escape })
            return;
        GetViewport().SetInputAsHandled();
        BackPressed();
    }
}
