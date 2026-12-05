using System;
using System.Collections.Generic;

internal static class ShortcutSmoke
{
    private static void Main()
    {
        if (Keyboard.IsShortcut("SYS")) throw new Exception("Unknown shortcut accepted");
        List<Keyboard.Input[]> writes = new List<Keyboard.Input[]>();
        if (!Keyboard.SendShortcut("CTRL_Z", events => { writes.Add(events); return (uint)events.Length; }))
            throw new Exception("Valid shortcut rejected");
        if (writes.Count != 1 || writes[0].Length != 4) throw new Exception("Shortcut must be one batch");
        Check(writes[0][0], 0xA2, 0);
        Check(writes[0][1], 0x5A, 0);
        Check(writes[0][2], 0x5A, 2);
        Check(writes[0][3], 0xA2, 2);
        writes.Clear();
        if (Keyboard.SendShortcut("CTRL_A", events => { writes.Add(events); return writes.Count == 1 ? 1u : (uint)events.Length; }))
            throw new Exception("Partial input reported as complete");
        if (writes.Count != 2 || writes[1].Length != 1) throw new Exception("Missing modifier cleanup");
        Check(writes[1][0], 0xA2, 2);
        Keyboard.SendShortcut("LEFT", events => { Check(events[0], 0x25, 1); Check(events[1], 0x25, 3); return 2; });
        Console.WriteLine("Shortcut allowlist, key order, extended keys and modifier release OK.");
    }

    private static void Check(Keyboard.Input input, ushort key, uint flags)
    {
        if (input.Data.Key.VirtualKey != key || input.Data.Key.Flags != flags) throw new Exception("Unexpected key event");
    }
}
