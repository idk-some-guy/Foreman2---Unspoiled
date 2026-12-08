using System;
using System.Threading.Tasks;

namespace Foreman.Kit.Platform.Linux {
    public interface IPortalSettings {
        Task<object?> ReadOneAsync(string settingsNamespace, string key);

        event Action<string, string, object?>? SettingChanged;
    }
}
