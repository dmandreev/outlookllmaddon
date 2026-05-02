using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace AdvDec.MailSage.Services;

internal static class KeyboardInputSimulator
{
    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;

    internal static readonly IntPtr MagicExtraInfo = new IntPtr(unchecked((int)0xDEADBEEF));

    // INPUT in Win32 is a union of MOUSEINPUT, KEYBDINPUT, HARDWAREINPUT.
    // We only use KEYBDINPUT, but the struct size must match the union size
    // (largest member = MOUSEINPUT) or SendInput returns ERROR_INVALID_PARAMETER.
    // Padding: MOUSEINPUT is 8 bytes larger than KEYBDINPUT on both x86 and x64.
    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public KEYBDINPUT ki;
        public int padding1;
        public int padding2;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    public static void SetForeground(IntPtr hWnd) => SetForegroundWindow(hWnd);

    public static IntPtr GetForeground() => GetForegroundWindow();

    public static void SendText(string text)
    {
        const int chunkSize = 32;
        for (int i = 0; i < text.Length; i += chunkSize)
        {
            int len = Math.Min(chunkSize, text.Length - i);
            var inputs = new List<INPUT>(len * 2);
            for (int j = 0; j < len; j++)
            {
                char ch = text[i + j];
                inputs.Add(new INPUT
                {
                    type = INPUT_KEYBOARD,
                    ki = new KEYBDINPUT
                    {
                        wScan = ch,
                        dwFlags = KEYEVENTF_UNICODE,
                        dwExtraInfo = MagicExtraInfo
                    }
                });
                inputs.Add(new INPUT
                {
                    type = INPUT_KEYBOARD,
                    ki = new KEYBDINPUT
                    {
                        wScan = ch,
                        dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP,
                        dwExtraInfo = MagicExtraInfo
                    }
                });
            }

            Send(inputs.ToArray());
        }
    }

    public static void SendKeyCombo(ushort modifierVk, ushort keyVk)
    {
        Send(new[]
        {
            MakeInput(modifierVk, 0),
            MakeInput(keyVk, 0),
            MakeInput(keyVk, KEYEVENTF_KEYUP),
            MakeInput(modifierVk, KEYEVENTF_KEYUP)
        });
    }

    public static void SendVirtualKey(ushort vk)
    {
        Send(new[]
        {
            MakeInput(vk, 0),
            MakeInput(vk, KEYEVENTF_KEYUP)
        });
    }

    private static INPUT MakeInput(ushort vk, uint flags)
    {
        return new INPUT
        {
            type = INPUT_KEYBOARD,
            ki = new KEYBDINPUT
            {
                wVk = vk,
                dwFlags = flags,
                dwExtraInfo = MagicExtraInfo
            }
        };
    }

    private static void Send(INPUT[] inputs)
    {
        if (inputs.Length == 0)
            return;

        int size = Marshal.SizeOf(typeof(INPUT));
        uint sent = SendInput((uint)inputs.Length, inputs, size);
        if (sent == 0)
        {
            AddInLogger.Warn($"KeyboardInputSimulator: SendInput failed. LastError={Marshal.GetLastWin32Error()}");
        }
    }
}
