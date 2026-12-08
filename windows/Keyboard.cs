using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal static class Keyboard
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Input { public uint Type; public Data Data; }

    [StructLayout(LayoutKind.Explicit)]
    internal struct Data
    {
        [FieldOffset(0)] public Key Key;
        [FieldOffset(0)] public Mouse Mouse;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Key
    {
        public ushort VirtualKey, Scan;
        public uint Flags, Time;
        public UIntPtr Extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Mouse
    {
        public int X, Y;
        public uint Data, Flags, Time;
        public UIntPtr Extra;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] input, int size);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    private static readonly Dictionary<string, ushort[]> Shortcuts = new Dictionary<string, ushort[]>(StringComparer.Ordinal)
    {
        { "TAB", new ushort[] { 0x09 } }, { "SHIFT_TAB", new ushort[] { 0xA0, 0x09 } },
        { "ESC", new ushort[] { 0x1B } }, { "LEFT", new ushort[] { 0x25 } },
        { "UP", new ushort[] { 0x26 } }, { "RIGHT", new ushort[] { 0x27 } },
        { "DOWN", new ushort[] { 0x28 } }, { "HOME", new ushort[] { 0x24 } },
        { "END", new ushort[] { 0x23 } }, { "DELETE", new ushort[] { 0x2E } },
        { "CTRL_A", new ushort[] { 0xA2, 0x41 } }, { "CTRL_C", new ushort[] { 0xA2, 0x43 } },
        { "CTRL_V", new ushort[] { 0xA2, 0x56 } }, { "CTRL_Z", new ushort[] { 0xA2, 0x5A } },
        { "CTRL_X", new ushort[] { 0xA2, 0x58 } }, { "CTRL_Y", new ushort[] { 0xA2, 0x59 } }
    };

    internal static bool IsShortcut(string name) { return Shortcuts.ContainsKey(name); }

    internal static bool Type(byte action, string text)
    {
        if (action == 4)
        {
            // A locally held modifier could change which command the window sees.
            if (IsDown(0x10) || IsDown(0x11) || IsDown(0x12) || IsDown(0x5B) || IsDown(0x5C)) return false;
            return SendShortcut(text, Transmit);
        }
        var events = new List<Input>();
        bool virtualKeys = false;
        if (action == 1) { Add(events, 0x0D, 0, 0); virtualKeys = true; }
        else if (action == 2) { Add(events, 0x08, 0, 0); virtualKeys = true; }
        else foreach (char character in text)
        {
            if (character == '\n') { Add(events, 0x0D, 0, 0); virtualKeys = true; }
            else if (character == '\t') { Add(events, 0x09, 0, 0); virtualKeys = true; }
            else if (!char.IsControl(character)) Add(events, 0, character, 4);
        }
        // Enter, Backspace e Tab são teclas reais: com Ctrl, Alt ou Win presos no PC virariam outro comando
        // (Alt+Tab, Ctrl+Enter). Shift fica de fora porque Shift+Enter é uso legítimo.
        if (virtualKeys && CommandModifierDown()) return false;
        return events.Count == 0 || Transmit(events.ToArray()) == events.Count;
    }

    private static bool IsDown(int key) { return GetAsyncKeyState(key) < 0; }

    private static bool CommandModifierDown() { return IsDown(0x11) || IsDown(0x12) || IsDown(0x5B) || IsDown(0x5C); }

    private static uint Transmit(Input[] events)
    {
        return SendInput((uint)events.Length, events, Marshal.SizeOf(typeof(Input)));
    }

    internal static bool SendShortcut(string name, Func<Input[], uint> transmit)
    {
        ushort[] keys;
        if (!Shortcuts.TryGetValue(name, out keys)) return false;
        var events = new Input[keys.Length * 2];
        for (int i = 0; i < keys.Length; i++)
        {
            ushort key = keys[i];
            uint flags = key >= 0x23 && key <= 0x28 || key == 0x2E ? 1u : 0u;
            events[i] = KeyEvent(key, 0, flags);
            events[events.Length - 1 - i] = KeyEvent(key, 0, flags | 2);
        }
        int delivered = (int)Math.Min(transmit(events), (uint)events.Length);
        if (delivered == events.Length) return true;
        int pressed = Math.Min(delivered, keys.Length) - Math.Max(0, delivered - keys.Length);
        if (pressed > 0)
        {
            var releases = new Input[pressed];
            Array.Copy(events, events.Length - pressed, releases, 0, pressed);
            transmit(releases);
        }
        return false;
    }

    private static void Add(List<Input> events, ushort key, ushort scan, uint flags)
    {
        events.Add(KeyEvent(key, scan, flags));
        events.Add(KeyEvent(key, scan, flags | 2));
    }

    private static Input KeyEvent(ushort key, ushort scan, uint flags)
    {
        return new Input { Type = 1, Data = new Data { Key = new Key {
            VirtualKey = key, Scan = scan, Flags = flags } } };
    }
}
