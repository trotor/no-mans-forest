using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Nmf.Client;

namespace Nmf.Game;

/// <summary>Whose work the game stands on (spec 2026-12-26-tips-design §3); the engine tells of its own parts itself.</summary>
public partial class CreditsView : CanvasLayer
{
    public string Language { get; set; } = "en";

    public override void _Ready()
    {
        Layer = 21; // over the settings
        bool fi = Language == "fi";
        var sheet = Page(fi ? "Tekijät ja lisenssit" : "Credits and licences", QueueFree);
        Sheet.Text(sheet.Body, Credits.Text(Language));
        Sheet.Item(sheet.Body, "Godot Engine", fi ? "Pelimoottorin ja sen osien lisenssit" : "The licences of the engine and its parts", () => Open("Godot Engine", Engine()));
        Sheet.Item(sheet.Body, ".NET, YamlDotNet", fi ? "Kirjastojen lisenssit" : "The licences of the libraries", () => Open(".NET, YamlDotNet", [Credits.Libraries]));
    }

    private Sheet Page(string heading, Action close)
    {
        var sheet = new Sheet { Behind = new Color(0.03f, 0.05f, 0.05f, 0.8f), Heading = heading, CloseText = Language == "fi" ? "Takaisin" : "Back", Closed = close };
        AddChild(sheet);
        return sheet;
    }

    private void Open(string heading, IEnumerable<string> texts)
    {
        Sheet sheet = null!;
        sheet = Page(heading, () => sheet.QueueFree());
        foreach (string text in texts)
            Sheet.Text(sheet.Body, text, 12);
    }

    private static IEnumerable<string> Engine()
    {
        yield return Godot.Engine.GetLicenseText();
        yield return string.Join("\n", Godot.Engine.GetCopyrightInfo().SelectMany(part => part["parts"].AsGodotArray<Godot.Collections.Dictionary>()
            .Select(p => $"{part["name"].AsString()}: © {string.Join("; © ", p["copyright"].AsStringArray())} ({p["license"].AsString()})")));
        foreach (var (name, text) in Godot.Engine.GetLicenseInfo())
            yield return $"{name.AsString()}\n\n{text.AsString()}";
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey { Pressed: true, Keycode: Key.Escape })
            return;
        GetViewport().SetInputAsHandled();
        QueueFree();
    }
}
