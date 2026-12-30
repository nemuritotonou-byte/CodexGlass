using System;
class Inspect {
    static void Main() {
        CodexGlass.Win.SetProcessDpiAwarenessContext(new IntPtr(-4));
        Console.WriteLine(CodexGlass.Win.Inspect());
    }
}
