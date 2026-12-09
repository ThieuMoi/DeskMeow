using System.Collections.Generic;

namespace DeskCat.Input;

public enum PawSide
{
    Left,
    Right,
    Either
}

public sealed record KeyCapInfo(
    int VkCode,
    string Label,
    double X,
    double Y,
    double Width,
    double Height,
    PawSide Paw)
{
    public bool IsAccent => VkCode is 0x1B or 0x0D;
    public bool IsModifier => Label.Length > 1;
}

public static class KeyboardLayout
{
    private const double CenterX = 108.0;
    private const double Gap = 1.1;

    public static IReadOnlyList<KeyCapInfo> Keys { get; } = BuildKeys();

    private static readonly Dictionary<int, KeyCapInfo> ByVk = BuildLookup();

    private static IReadOnlyList<KeyCapInfo> BuildKeys()
    {
        var list = new List<KeyCapInfo>(61);

        void AddRow(double totalWidth, double y, double height, (int Vk, string Label, double Units, PawSide Paw)[] items)
        {
            double unit = (totalWidth + Gap) / 15.0;
            double x = CenterX - totalWidth / 2.0;
            foreach (var (vk, label, units, paw) in items)
            {
                double w = units * unit - Gap;
                list.Add(new KeyCapInfo(vk, label, x, y, w, height, paw));
                x += units * unit;
            }
        }

        // d = 0 (top row, closest to cat): Row 4 reversed L-to-R (15.0u)
        AddRow(172.0, 5.0, 6.8, new[]
        {
            (0xA3, "Ctl", 1.25, PawSide.Right),
            (0x5D, "App", 1.25, PawSide.Right),
            (0x5C, "Win", 1.25, PawSide.Right),
            (0xA5, "Alt", 1.25, PawSide.Right),
            (0x20, "",    6.25, PawSide.Either),
            (0xA4, "Alt", 1.25, PawSide.Left),
            (0x5B, "Win", 1.25, PawSide.Left),
            (0xA2, "Ctl", 1.25, PawSide.Left)
        });

        // d = 1: Row 3 reversed L-to-R (15.0u)
        AddRow(179.5, 13.0, 7.15, new[]
        {
            (0xA1, "Shf", 2.75, PawSide.Right),
            (0xBF, "/",   1.0,  PawSide.Right),
            (0xBE, ".",   1.0,  PawSide.Right),
            (0xBC, ",",   1.0,  PawSide.Right),
            (0x4D, "M",   1.0,  PawSide.Right),
            (0x4E, "N",   1.0,  PawSide.Right),
            (0x42, "B",   1.0,  PawSide.Left),
            (0x56, "V",   1.0,  PawSide.Left),
            (0x43, "C",   1.0,  PawSide.Left),
            (0x58, "X",   1.0,  PawSide.Left),
            (0x5A, "Z",   1.0,  PawSide.Left),
            (0xA0, "Shf", 2.25, PawSide.Left)
        });

        // d = 2: Row 2 reversed L-to-R (15.0u)
        AddRow(187.0, 21.4, 7.5, new[]
        {
            (0x0D, "Ent", 2.25, PawSide.Right),
            (0xDE, "'",   1.0,  PawSide.Right),
            (0xBA, ";",   1.0,  PawSide.Right),
            (0x4C, "L",   1.0,  PawSide.Right),
            (0x4B, "K",   1.0,  PawSide.Right),
            (0x4A, "J",   1.0,  PawSide.Right),
            (0x48, "H",   1.0,  PawSide.Right),
            (0x47, "G",   1.0,  PawSide.Left),
            (0x46, "F",   1.0,  PawSide.Left),
            (0x44, "D",   1.0,  PawSide.Left),
            (0x53, "S",   1.0,  PawSide.Left),
            (0x41, "A",   1.0,  PawSide.Left),
            (0x14, "Cap", 1.75, PawSide.Left)
        });

        // d = 3: Row 1 reversed L-to-R (15.0u)
        AddRow(194.5, 30.2, 7.85, new[]
        {
            (0xDC, "\\",  1.5,  PawSide.Right),
            (0xDD, "]",   1.0,  PawSide.Right),
            (0xDB, "[",   1.0,  PawSide.Right),
            (0x50, "P",   1.0,  PawSide.Right),
            (0x4F, "O",   1.0,  PawSide.Right),
            (0x49, "I",   1.0,  PawSide.Right),
            (0x55, "U",   1.0,  PawSide.Right),
            (0x59, "Y",   1.0,  PawSide.Right),
            (0x54, "T",   1.0,  PawSide.Left),
            (0x52, "R",   1.0,  PawSide.Left),
            (0x45, "E",   1.0,  PawSide.Left),
            (0x57, "W",   1.0,  PawSide.Left),
            (0x51, "Q",   1.0,  PawSide.Left),
            (0x09, "Tab", 1.5,  PawSide.Left)
        });

        // d = 4 (bottom row, closest to viewer): Row 0 reversed L-to-R (15.0u)
        AddRow(202.0, 39.4, 8.2, new[]
        {
            (0x08, "Bk",  2.0,  PawSide.Right),
            (0xBB, "=",   1.0,  PawSide.Right),
            (0xBD, "-",   1.0,  PawSide.Right),
            (0x30, "0",   1.0,  PawSide.Right),
            (0x39, "9",   1.0,  PawSide.Right),
            (0x38, "8",   1.0,  PawSide.Right),
            (0x37, "7",   1.0,  PawSide.Right),
            (0x36, "6",   1.0,  PawSide.Left),
            (0x35, "5",   1.0,  PawSide.Left),
            (0x34, "4",   1.0,  PawSide.Left),
            (0x33, "3",   1.0,  PawSide.Left),
            (0x32, "2",   1.0,  PawSide.Left),
            (0x31, "1",   1.0,  PawSide.Left),
            (0x1B, "Esc", 1.0,  PawSide.Left)
        });

        return list;
    }

    private static Dictionary<int, KeyCapInfo> BuildLookup()
    {
        var map = new Dictionary<int, KeyCapInfo>(Keys.Count + 4);
        foreach (var k in Keys)
        {
            map[k.VkCode] = k;
        }
        return map;
    }

    public static bool TryGetKey(int vkCode, out KeyCapInfo? info)
    {
        int normalized = NormalizeVk(vkCode);
        return ByVk.TryGetValue(normalized, out info);
    }

    public static PawSide GetPawForVk(int vkCode)
    {
        int normalized = NormalizeVk(vkCode);
        if (ByVk.TryGetValue(normalized, out var info))
        {
            return info.Paw;
        }

        // Function keys F1-F6 -> Left, F7-F12 -> Right
        if (normalized >= 0x70 && normalized <= 0x75) return PawSide.Left;
        if (normalized >= 0x76 && normalized <= 0x7B) return PawSide.Right;

        // Tilde/Grave (`) -> Left
        if (normalized == 0xC0) return PawSide.Left;

        // Arrow keys, navigation, numpad -> Right
        return PawSide.Right;
    }

    private static int NormalizeVk(int vkCode) => vkCode switch
    {
        0x10 => 0xA0, // generic Shift -> LShift
        0x11 => 0xA2, // generic Ctrl -> LCtrl
        0x12 => 0xA4, // generic Alt -> LAlt
        _ => vkCode
    };
}
