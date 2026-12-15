using System.Runtime.InteropServices;

// One query for the combined left/right Shift modifier. No listener or polling loop.
const int Shift = 0x10;
Console.WriteLine((GetAsyncKeyState(Shift) & 0x8000) != 0 ? "down" : "up");

[DllImport("user32.dll")]
static extern short GetAsyncKeyState(int virtualKey);
