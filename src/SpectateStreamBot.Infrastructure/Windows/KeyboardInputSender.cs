using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SpectateStreamBot.Infrastructure.Windows;

public sealed class KeyboardInputSender
{
    private const uint InputKeyboard = 1;
    private const uint KeyEventScancode = 0x0008;
    private const uint KeyEventKeyUp = 0x0002;
    private const uint MapVkToVsc = 0;

    private static readonly IReadOnlyDictionary<string, ushort> VirtualKeys =
        new Dictionary<string, ushort>(StringComparer.OrdinalIgnoreCase)
        {
            ["0"] = 0x30,
            ["1"] = 0x31,
            ["2"] = 0x32,
            ["3"] = 0x33,
            ["4"] = 0x34,
            ["5"] = 0x35,
            ["6"] = 0x36,
            ["7"] = 0x37,
            ["8"] = 0x38,
            ["9"] = 0x39,
            ["D"] = 0x44,
            ["E"] = 0x45,
            ["F7"] = 0x76,
            ["Q"] = 0x51,
            ["R"] = 0x52,
            ["T"] = 0x54,
            ["W"] = 0x57,
            ["Numpad0"] = 0x60,
            ["Numpad1"] = 0x61,
            ["Numpad2"] = 0x62,
            ["Numpad3"] = 0x63,
            ["Numpad4"] = 0x64,
            ["Numpad5"] = 0x65,
            ["Numpad6"] = 0x66,
            ["Numpad7"] = 0x67,
            ["Numpad8"] = 0x68,
            ["Numpad9"] = 0x69
        };

    public async Task SendKeysAsync(
        IReadOnlyList<string> keys,
        TimeSpan delayBetweenKeys,
        CancellationToken cancellationToken)
    {
        for (int index = 0; index < keys.Count; index++)
        {
            await SendKeyAsync(keys[index], cancellationToken);
            if (index < keys.Count - 1 && delayBetweenKeys > TimeSpan.Zero)
            {
                await Task.Delay(delayBetweenKeys, cancellationToken);
            }
        }
    }

    public Task SendKeyAsync(string key, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!VirtualKeys.TryGetValue(key, out ushort virtualKey))
        {
            throw new ArgumentException($"Unsupported keyboard input key '{key}'.", nameof(key));
        }

        ushort scanCode = (ushort)NativeMethods.MapVirtualKey(virtualKey, MapVkToVsc);
        if (scanCode == 0)
        {
            throw new ArgumentException($"Unsupported keyboard input key '{key}'.", nameof(key));
        }

        NativeMethods.Input[] inputs =
        [
            CreateKeyboardInput(scanCode, keyUp: false),
            CreateKeyboardInput(scanCode, keyUp: true)
        ];
        uint sent = NativeMethods.SendInput(
            (uint)inputs.Length,
            inputs,
            Marshal.SizeOf<NativeMethods.Input>());
        if (sent != inputs.Length)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"SendInput sent {sent} of {inputs.Length} events.");
        }

        return Task.CompletedTask;
    }

    private static NativeMethods.Input CreateKeyboardInput(ushort scanCode, bool keyUp) =>
        new()
        {
            Type = InputKeyboard,
            Union = new NativeMethods.InputUnion
            {
                KeyboardInput = new NativeMethods.KeyboardInput
                {
                    VirtualKey = 0,
                    ScanCode = scanCode,
                    Flags = KeyEventScancode | (keyUp ? KeyEventKeyUp : 0),
                    Time = 0,
                    ExtraInfo = UIntPtr.Zero
                }
            }
        };
}
