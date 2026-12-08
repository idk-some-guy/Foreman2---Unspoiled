using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using System;

namespace Foreman.Kit.Tests.support {
    internal sealed class LinuxTokenScope : IDisposable {
        private readonly ResourceInclude tokens = new(new Uri("avares://Foreman.Kit/")) { Source = new Uri("avares://Foreman.Kit/Themes/Tokens.Linux.axaml") };

        public LinuxTokenScope() => Application.Current!.Resources.MergedDictionaries.Add(tokens);

        public void Dispose() => Application.Current!.Resources.MergedDictionaries.Remove(tokens);
    }
}
