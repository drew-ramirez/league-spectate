using System.ComponentModel;
using System.Runtime.InteropServices;

namespace SpectateStreamBot.Infrastructure.Windows;

public sealed class MouseInputSender
{
    private const uint InputMouse = 0;
    private const uint MouseEventLeftDown = 0x0002;
    private const uint MouseEventLeftUp = 0x0004;

    public Task ClickClientRatioAsync(
        IntPtr windowHandle,
        double xRatio,
        double yRatio,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!NativeMethods.GetClientRect(windowHandle, out NativeMethods.Rect rectangle))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to read window client rectangle.");
        }

        int width = Math.Max(1, rectangle.Right - rectangle.Left);
        int height = Math.Max(1, rectangle.Bottom - rectangle.Top);
        NativeMethods.Point point = new()
        {
            X = rectangle.Left + (int)Math.Round(width * Math.Clamp(xRatio, 0.0, 1.0)),
            Y = rectangle.Top + (int)Math.Round(height * Math.Clamp(yRatio, 0.0, 1.0))
        };

        if (!NativeMethods.ClientToScreen(windowHandle, ref point))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to convert client point to screen coordinates.");
        }

        if (!NativeMethods.SetCursorPos(point.X, point.Y))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to move mouse cursor.");
        }

        NativeMethods.Input[] inputs =
        [
            CreateMouseInput(MouseEventLeftDown),
            CreateMouseInput(MouseEventLeftUp)
        ];
        uint sent = NativeMethods.SendInput(
            (uint)inputs.Length,
            inputs,
            Marshal.SizeOf<NativeMethods.Input>());
        if (sent != inputs.Length)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), $"SendInput sent {sent} of {inputs.Length} mouse events.");
        }

        return Task.CompletedTask;
    }

    private static NativeMethods.Input CreateMouseInput(uint flags) =>
        new()
        {
            Type = InputMouse,
            Union = new NativeMethods.InputUnion
            {
                MouseInput = new NativeMethods.MouseInput
                {
                    X = 0,
                    Y = 0,
                    MouseData = 0,
                    Flags = flags,
                    Time = 0,
                    ExtraInfo = UIntPtr.Zero
                }
            }
        };
}
