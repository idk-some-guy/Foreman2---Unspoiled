using Foreman.Kit.Platform;

namespace Foreman.App.Views {
    internal static class StepperWidths {
        public static double Total(double builtWidth) => Chrome.Current == UiChrome.Gnome ? builtWidth + 28 : builtWidth;

        public static double Fixed => Chrome.Current == UiChrome.Gnome ? 100 : double.NaN;
    }
}
