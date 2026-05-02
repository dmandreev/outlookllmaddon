using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace AdvDec.MailSage.Services;

internal sealed class UserKeyboardMonitor : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;

    private readonly CancellationTokenSource _cts;
    private readonly LowLevelKeyboardProc _proc;
    private readonly IntPtr _hookId;
    private bool _disposed;

    private UserKeyboardMonitor(CancellationTokenSource cts)
    {
        _cts = cts;
        _proc = HookCallback;

        _hookId = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, IntPtr.Zero, 0);
        if (_hookId == IntPtr.Zero)
        {
            AddInLogger.Warn($"UserKeyboardMonitor: SetWindowsHookEx failed. LastError={Marshal.GetLastWin32Error()}");
        }
        else
        {
            AddInLogger.Info("UserKeyboardMonitor: global keyboard hook installed.");
        }
    }

    public static UserKeyboardMonitor Start(CancellationTokenSource cts)
    {
        return new UserKeyboardMonitor(cts);
    }

    private IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
        {
            var hookStruct = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if (hookStruct.dwExtraInfo != KeyboardInputSimulator.MagicExtraInfo)
            {
                AddInLogger.Info($"UserKeyboardMonitor: user key detected (vk={hookStruct.vkCode}). Cancelling operation.");
                try
                {
                    _cts.Cancel();
                }
                catch (ObjectDisposedException)
                {
                    // Already disposed
                }
            }
        }

        return CallNextHookEx(_hookId, nCode, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        if (_hookId != IntPtr.Zero)
        {
            bool unhooked = UnhookWindowsHookEx(_hookId);
            AddInLogger.Info($"UserKeyboardMonitor: global keyboard hook removed (success={unhooked}).");
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT
    {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
}
