using System.Windows.Input;

namespace Kashaf.Models;

public static class TriggerKeyHelper
{
    public const int VK_SHIFT = 0x10;
    public const int VK_CONTROL = 0x11;
    public const int VK_MENU = 0x12;
    public const int VK_LWIN = 0x5B;
    public const int VK_RWIN = 0x5C;
    public const int VK_LSHIFT = 0xA0;
    public const int VK_RSHIFT = 0xA1;
    public const int VK_LCONTROL = 0xA2;
    public const int VK_RCONTROL = 0xA3;
    public const int VK_LMENU = 0xA4;
    public const int VK_RMENU = 0xA5;

    public static int NormalizeVk(int vk) => vk switch
    {
        VK_LSHIFT or VK_RSHIFT => VK_SHIFT,
        VK_LCONTROL or VK_RCONTROL => VK_CONTROL,
        VK_LMENU or VK_RMENU => VK_MENU,
        VK_RWIN => VK_LWIN,
        _ => vk
    };

    public static List<int> FromLegacyOption(TriggerKeyOption option) => option switch
    {
        TriggerKeyOption.AnyShift or TriggerKeyOption.LeftShift or TriggerKeyOption.RightShift => [VK_SHIFT],
        TriggerKeyOption.LeftAlt or TriggerKeyOption.RightAlt => [VK_MENU],
        TriggerKeyOption.LeftCtrl => [VK_CONTROL],
        _ => [VK_SHIFT]
    };

    public static string Format(IEnumerable<int> vks)
    {
        var normalized = vks
            .Select(NormalizeVk)
            .Distinct()
            .OrderBy(GetSortOrder)
            .ThenBy(vk => vk)
            .Select(FormatSingleKey)
            .ToList();

        return normalized.Count == 0 ? "Shift" : string.Join(" + ", normalized);
    }

    private static int GetSortOrder(int vk) => vk switch
    {
        VK_CONTROL => 0,
        VK_MENU => 1,
        VK_SHIFT => 2,
        VK_LWIN => 3,
        _ => 10
    };

    private static string FormatSingleKey(int vk) => vk switch
    {
        VK_CONTROL => "Ctrl",
        VK_MENU => "Alt",
        VK_SHIFT => "Shift",
        VK_LWIN => "Win",
        _ => FormatWpfKey(KeyInterop.KeyFromVirtualKey(vk))
    };

    private static string FormatWpfKey(Key key)
    {
        var name = key.ToString();
        if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1]))
            return name[1].ToString();

        return key switch
        {
            Key.OemPlus => "+",
            Key.OemMinus => "-",
            Key.OemComma => ",",
            Key.OemPeriod => ".",
            Key.OemQuestion => "/",
            Key.OemTilde => "`",
            Key.OemOpenBrackets => "[",
            Key.OemCloseBrackets => "]",
            Key.OemPipe => "\\",
            Key.OemSemicolon => ";",
            Key.OemQuotes => "'",
            Key.Return => "Enter",
            Key.Back => "Backspace",
            Key.Capital => "CapsLock",
            _ => name
        };
    }
}
