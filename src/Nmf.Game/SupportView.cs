using System;
using Godot;
using Nmf.Client;

namespace Nmf.Game;

/// <summary>Leaving a tip, and the thanks for it (spec 2026-12-26-tips-design §1–2).</summary>
public partial class SupportView : CanvasLayer
{
    public string Language { get; set; } = "en";
    public Action MenPressed { get; set; } = () => { };
    public Action BackPressed { get; set; } = () => { };

    private readonly Button[] _tips = new Button[Shop.Tips];
    private Label _says = null!, _thanks = null!;
    private Button _men = null!, _restore = null!;

    public override void _Ready()
    {
        Layer = 10;
        bool fi = Language == "fi";
        Shop.Ask();
        var sheet = new Sheet
        {
            Behind = new Color(0.03f, 0.05f, 0.05f, 0.8f), Widest = 640, Heading = fi ? "Tue peliä" : "Support the game",
            CloseText = fi ? "Takaisin" : "Back", Closed = () => BackPressed(),
        };
        AddChild(sheet);
        _thanks = Sheet.Text(sheet.Body, SupportText.Thanks(Language), 20);
        _men = Ui.TouchButton(fi ? "Omat miehet: nimet ja kasvot" : "Your men: names and faces", () => MenPressed());
        Ui.Highlight(_men);
        sheet.Body.AddChild(_men);
        Sheet.Text(sheet.Body, SupportText.Pitch(Language));
        var row = Ui.Row();
        for (int i = 0; i < Shop.Tips; i++)
        {
            int tip = i;
            _tips[i] = Ui.TouchButton("", () => Shop.Buy(tip));
            _tips[i].CustomMinimumSize = new Vector2(96, 62);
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
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Keycode: Key.Escape })
            return;
        GetViewport().SetInputAsHandled();
        BackPressed();
    }
}
