using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// The keys the player can choose on the Settings page, remembered between sessions. A key is written as
// the device and the button on it, like "Keyboard/q" or "Mouse/rightButton".
//
// To add another one: add it to Action, Defaults and SaveNames, and make a row for it in TextMenu.MakeSettings.
public static class GameKeys
{
    public enum Action { Zoom }

    private static readonly string[] Defaults = { "Keyboard/q" };
    private static readonly string[] SaveNames = { "Keys.Zoom" };

    // What the rest of the game uses, so it can't be chosen. Keep this up to date.
    private static readonly Dictionary<string, string> Taken = new Dictionary<string, string>
    {
        { "Keyboard/w", "walking" }, { "Keyboard/a", "walking" }, { "Keyboard/s", "walking" }, { "Keyboard/d", "walking" },
        { "Keyboard/upArrow", "walking" }, { "Keyboard/leftArrow", "walking" }, { "Keyboard/downArrow", "walking" }, { "Keyboard/rightArrow", "walking" },
        { "Keyboard/leftShift", "running" }, { "Keyboard/space", "jumping" }, { "Keyboard/e", "picking up" }, { "Keyboard/tab", "the backpack" },
        { "Keyboard/1", "the hotbar" }, { "Keyboard/2", "the hotbar" }, { "Keyboard/3", "the hotbar" }, { "Keyboard/4", "the hotbar" }, { "Keyboard/5", "the hotbar" },
        { "Keyboard/escape", "this menu" }, { "Keyboard/f9", "testing" }, { "Keyboard/enter", "the chat" }, { "Keyboard/numpadEnter", "the chat" }, { "Mouse/leftButton", "using items" },
        { "Keyboard/leftMeta", "Windows" }, { "Keyboard/rightMeta", "Windows" }, { "Keyboard/contextMenu", "Windows" }, { "Keyboard/printScreen", "Windows" },
    };

    private static readonly string[] MouseButtons = { "leftButton", "rightButton", "middleButton", "backButton", "forwardButton" };

    private static readonly ButtonControl[] found = new ButtonControl[Defaults.Length];

    public static bool IsHeld(Action action)
    {
        ButtonControl button = found[(int)action];
        if (button == null || !button.device.added) button = found[(int)action] = Find(Get(action));
        return button != null && button.isPressed;
    }

    public static string Get(Action action) => GameCopy.GetString(SaveNames[(int)action], Defaults[(int)action]);

    public static bool IsDefault(Action action) => Get(action) == Defaults[(int)action];

    public static void Set(Action action, string key)
    {
        GameCopy.SetString(SaveNames[(int)action], key);
        PlayerPrefs.Save();
        found[(int)action] = null;
    }

    public static void Reset(Action action) => Set(action, Defaults[(int)action]);

    // The key or mouse button that went down in this frame, or null.
    public static string PressedNow()
    {
        if (Keyboard.current != null)
        {
            foreach (KeyControl key in Keyboard.current.allKeys)
            {
                if (key != null && key.wasPressedThisFrame) return "Keyboard/" + key.name;
            }
        }
        if (Mouse.current != null)
        {
            foreach (string name in MouseButtons)
            {
                if (Mouse.current.TryGetChildControl<ButtonControl>(name) is ButtonControl button && button.wasPressedThisFrame) return "Mouse/" + name;
            }
        }
        return null;
    }

    // What this key is already used for, or null when it is free.
    public static string UsedFor(string key, Action except)
    {
        if (Taken.TryGetValue(key, out string use)) return use;
        for (int i = 0; i < Defaults.Length; i++)
        {
            if (i != (int)except && Get((Action)i) == key) return ((Action)i).ToString().ToLowerInvariant();
        }
        return null;
    }

    // As it is written on the player's own keyboard.
    public static string NameOf(string key)
    {
        switch (key)
        {
            case "Mouse/leftButton": return "Left mouse";
            case "Mouse/rightButton": return "Right mouse";
            case "Mouse/middleButton": return "Middle mouse";
            case "Mouse/backButton": return "Side button 1";
            case "Mouse/forwardButton": return "Side button 2";
        }
        ButtonControl button = Find(key);
        string name = button != null ? button.displayName : key.Substring(key.IndexOf('/') + 1);
        return name.Length == 1 ? name.ToUpperInvariant() : name;
    }

    private static ButtonControl Find(string key)
    {
        int slash = key.IndexOf('/');
        InputDevice device = key.StartsWith("Mouse") ? (InputDevice)Mouse.current : Keyboard.current;
        return device != null && slash > 0 ? device.TryGetChildControl<ButtonControl>(key.Substring(slash + 1)) : null;
    }
}
