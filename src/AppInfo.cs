using System.Reflection;
using Gerson.InputPet;

[assembly: AssemblyTitle(AppInfo.Name)]
[assembly: AssemblyProduct(AppInfo.Name)]
[assembly: AssemblyDescription("键鼠联动桌宠")]
[assembly: AssemblyVersion(AppInfo.Version)]
[assembly: AssemblyFileVersion(AppInfo.Version)]
[assembly: AssemblyInformationalVersion(AppInfo.Version)]

namespace Gerson.InputPet {
    internal static class AppInfo {
        public const string Name="键鼠搭子";
        public const string Version="1.2.13";
        public const string DisplayName=Name+" v"+Version;
    }
}
