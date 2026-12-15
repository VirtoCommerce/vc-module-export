using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using VirtoCommerce.Platform.Core.Settings;

namespace VirtoCommerce.ExportModule.Core
{
    [ExcludeFromCodeCoverage]
    public static class ModuleConstants
    {
        public static class Security
        {
            public static class Permissions
            {
                public const string Access = "export:access";
                public const string Download = "export:download";

                public static readonly string[] AllPermissions = { Access, Download };
            }
        }

        public static class Settings
        {
            public static class General
            {
                public const int DefaultFileRetentionDays = 7;

                public static SettingDescriptor ExportFileNameTemplate = new SettingDescriptor
                {
                    Name = "Export.FileNameTemplate",
                    ValueType = SettingValueType.ShortText,
                    GroupName = "Generic Export|General",
                    DefaultValue = "export_{0:yyyyMMddHHmmss}"
                };

                public static SettingDescriptor FileRetentionEnabled { get; } = new()
                {
                    Name = "Export.FileRetention.Enabled",
                    ValueType = SettingValueType.Boolean,
                    GroupName = "Generic Export|General",
                    DefaultValue = false,
                };

                public static SettingDescriptor FileRetentionDays { get; } = new()
                {
                    Name = "Export.FileRetention.Days",
                    ValueType = SettingValueType.PositiveInteger,
                    GroupName = "Generic Export|General",
                    DefaultValue = DefaultFileRetentionDays,
                };

                public static SettingDescriptor FileRetentionCron { get; } = new()
                {
                    Name = "Export.FileRetention.Cron",
                    ValueType = SettingValueType.Cron,
                    GroupName = "Generic Export|General",
                    DefaultValue = "0 3 * * *",
                };

                public static IEnumerable<SettingDescriptor> AllSettings
                {
                    get
                    {
                        yield return ExportFileNameTemplate;
                        yield return FileRetentionEnabled;
                        yield return FileRetentionDays;
                        yield return FileRetentionCron;
                    }
                }
            }

            public static IEnumerable<SettingDescriptor> AllSettings => General.AllSettings;
        }
    }
}
