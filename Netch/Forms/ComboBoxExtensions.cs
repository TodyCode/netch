using System.Runtime.InteropServices;

namespace Netch.Forms;

internal static class ComboBoxExtensions
{
    [StructLayout(LayoutKind.Sequential)]
    private struct ComboBoxInfo
    {
        public int Size;
        public Rectangle Item;
        public Rectangle Button;
        public int ButtonState;
        public IntPtr Combo;
        public IntPtr Edit;
        public IntPtr List;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetComboBoxInfo(IntPtr hwnd, ref ComboBoxInfo info);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, bool erase);

    public static void InvalidateDropDown(this ComboBox comboBox)
    {
        if (!comboBox.DroppedDown)
            return;
        var info = new ComboBoxInfo { Size = Marshal.SizeOf<ComboBoxInfo>() };
        if (GetComboBoxInfo(comboBox.Handle, ref info) && info.List != IntPtr.Zero)
            InvalidateRect(info.List, IntPtr.Zero, true);
    }
}
