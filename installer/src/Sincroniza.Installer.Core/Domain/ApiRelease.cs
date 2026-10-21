using System.Collections.Generic;

namespace Sincroniza.Installer.Core.Domain
{
    /// <summary>
    /// The URL and hashes are fixed in source so a compromised download or mirror cannot change what gets installed.
    /// It is a value object rather than constants so tests can supply a release made of fake files.
    /// </summary>
    public sealed class ApiRelease
    {
        public ApiRelease(string gameVersion, int version, string url, string zipSha256, long zipSize,
            IReadOnlyDictionary<string, string> files)
        {
            GameVersion = gameVersion;
            Version = version;
            Url = url;
            ZipSha256 = zipSha256;
            ZipSize = zipSize;
            Files = files;
        }

        public string GameVersion { get; }
        public int Version { get; }
        public string Url { get; }
        public string ZipSha256 { get; }
        public long ZipSize { get; }

        /// <summary>File name inside hollow_knight_Data/Managed mapped to its SHA-256.</summary>
        public IReadOnlyDictionary<string, string> Files { get; }

        /// <summary>Hashes match both the GitHub release digest and the hk-modding/modlinks ApiLinks.xml.</summary>
        public static ApiRelease Official { get; } = new ApiRelease(
            "1.5.78.11833",
            77,
            "https://github.com/hk-modding/api/releases/download/1.5.78.11833-77/moddingapi.v77.windows.zip",
            "bc9f0db3d0916b05cd5a2420bb602fb1b239ce3ff6c289fd84bffb682fb8f1d6",
            7024251,
            new Dictionary<string, string>
            {
                ["Assembly-CSharp.dll"] = "5944411bd93830369390a4b51766ee68c4ab26195b299e25a07b5e7d0e00086d",
                ["Assembly-CSharp.xml"] = "0b6631c0633f05a3e4528cd6beed4110801f23f45ebe356a575041c37989b5c5",
                ["MMHOOK_Assembly-CSharp.dll"] = "8f88e808f31e6cf05c17b0d34fbecf33eee14a2c977a33239a86be61f9408222",
                ["MMHOOK_PlayMaker.dll"] = "d012e32231075b69815168578dc56083ea75ca622ea20a4ee52a2bac88a68b4b",
                ["Mono.Cecil.dll"] = "96fa99d63cd84b76eb37505afc603d404e12fd5cb27e8caa1581aad97b74ae69",
                ["MonoMod.RuntimeDetour.dll"] = "eb9675467415eee630deaaab6564cd8cf21a8b560cfc831d212b869d74f3732f",
                ["MonoMod.Utils.dll"] = "0dbf037994d4b3876fd2653b04807947f7898b479365c74de8b183d15489d1fe",
                ["Newtonsoft.Json.dll"] = "22c023edcb9735956886d5b7227cfe6570da37611e367e23cb1bc64ce7537d99",
                ["README.md"] = "d269d430b8c211c3174cac57e41356146c3cf47453797f49c491384dd226481f",
                ["mscorlib.dll"] = "356e3b1f103313773263feb40e505403bf93f17a86d646d395717f19399ab819",
                ["mscorlib.xml"] = "eec5ec849b5e0e3ba252f03ae345942daea12465e01dd66bc6c3f4a3213817bb",
                ["unityscenerepacker.dll"] = "12d8eb22befe001f8a92e1df05af5db25efa9b4d95345e8e12615feba4a6b004"
            });
    }
}
