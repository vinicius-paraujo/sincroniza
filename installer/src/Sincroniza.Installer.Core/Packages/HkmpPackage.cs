using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Sincroniza.Installer.Core.Localization;
using Sincroniza.Installer.Core.Reading;

namespace Sincroniza.Installer.Core.Packages;

/// <summary>
/// Pins the HKMP fork prepared for Sincroniza, rather than accepting any assembly labelled 3.0.0.
/// </summary>
/// <remarks>
/// The files stay loose in a folder instead of inside the executable: an exe that carries and unpacks other
/// binaries is what antivirus heuristics flag as a dropper. Pinned hashes keep a swapped file from being installed.
/// </remarks>
public sealed class HkmpPackage
{
    public const string Version = "3.0.0";
    public const string FolderName = "payload";

    private static readonly IReadOnlyDictionary<string, string> Pinned = new Dictionary<string, string>
    {
        ["HKMP.dll"] = "0ae75b6910650fa436b822916d82f05e6766c363711e1bb32b37966ae4f86b8f",
        ["BouncyCastle.Cryptography.dll"] = "3d7ced058d7264036323f8cfd87d3203761b5fe45dfddf1ebce069c1e36b81b8",
    };

    private static readonly HashSet<string> PreviousBuilds = new HashSet<string>
    {
        "32ec5036da1ec4119db7b33f4b6c375522f49b98b8ad4e5239408f6ea453e1b0",
        "4d44e0f7a7cf16abf28b74690701e98de34e3f8ba2fde91646c9b33f421c309c",
        "f46f3cdf932e3cd9b9861532d6c5733c372b8efe05ee653036b72c2006208a2e",
        "c5b0071fa062af083b47e0a37699001facd2c726429f24c6091b956d145f9039",
        "49fa592750c9272b1cabd89a8901cfed49d0c8baccb3a783b1ca1824d3d1e371",
        "b1de51327b46ef6955cae862415d301dd787ecd04f4999af56a272b45d47d16c",
        "53886ec530e8e634cede477138d528604e40063cea5ea5165b7cf14749f08516",
        "fa9d8ab4d949c1450eaf06fa6b8542a42b0a6dd86ccaa4381dc9ab7897c98208",
        "971676af897ac7cdc35d56f13db0129daf1438f2715e87e0b8b486411a1ba77c",
        "953a5e5da6aaf42b82ce995cb57bc31cae037833d2f45c22b4613e44a3e034a7",
        "0c4bf376c34cbb41b8733d8bfb4a8a37e886b33e54a910cc1034387cf47a76c1",
        "438bc59a0175b0058850d0b8ea25afc6f5f6374467f0c289ce0585aa4174d36d",
        "38e6b6c41ed825267e04b871915cd8f75de801937842a5d82135ca47a785c40b",
        "4068ac142c91df2f37e26c60323109e281c67713dbddac5fefac0d70fa0939ab",
        "8020e08feab508216b28d99bb5b3d59886bcbd9719bb711e255e001d41767017",
        "194d7ffd6d25868696ec7889c4b9b66711e6e58661c1fdbef52305d892d7dae1",
        "ab8bf387a0fb23370a302b1a9bc08fef4fec99b517bd6426e1034b72ffa4f29e",
        "448e9de3ca1b65cc98119ff79302bbb12de556309f6b1d509c6bdc9a0093a52c",
        "d3de401671d44be8acd302032de637cac9dcfb605e9650a254a1b623e29cd052",
        "b3cc4580d83de4a0d5d3724bba04f71a7ce9b171ec82e81cc66a6ffb5a724c2e",
        "42703aa42bf7de5fe2370844dba03a2b231dc93d2f7501d5ff218764380da276",
        "80545414976443deaed48e35dbdf6aeb9e92f3b110c5419247ce467c0850939c",
        "34336ba34370b9fb67e832e9b56e32818c2c7166956397e7482b20812666fe59",
        "01734a38f086fe195ea6e816d7084c87f5ec5d3ca52bca594d57dd4bc13a63eb",
        "0add98f67fa99044af98209a4ddc5dce5cd9f708290d5e0566708635a5941def",
        "34503dd767a85cfb2e00d5952a4e051069896aa0e159456cfafcb10d001929dc",
        "c765c29cd43d9432ae7e988f93c092bfeb45cfec78172d614efdab3e5f6f6f19",
        "acdef2b0647a2fb41bad841f2689403ccad2d582c9609d610165c378171e5a61",
        "64847ea3bc5fb4c4c0d9f49abaa186e1f622e85b1c52b8ebd1d0d64943a80d66",
        "aba1f758c571e705ca4989ae31ef6513701c2b6efa837557273b88cfe40098a5",
        "93d722b34eb13d9c225938c13aa1868fe889100fc78946bd1afda92772d5d401",
        "c4282b6b87fb2e9a74500b4ad323c368a92223194049d50ab0ac609fa216d6d7",
        "8b695812cf6b43decd377b229cd934d7825102d8d882de38213216f1ad05204d",
        "4d135b1a128ddfb95b3de2092fd6808c72860df714c7c8473948cda8f80e4cda",
        "3040be42a4a5f8f03bafdac7a27349e70727f4cae69055c668c761e47476350d",
        "1f5d3f3ddec6a407c1511283b2e1502bd9deb0716b8beafa5081ba2eb16f7e56",
        "9e52a9606b458e4b6acd415ebbcca5f838e021294ebb066d4a61c5d363915199",
        "e0cc1776f7984b22467758368a1bed48d92f629283613a58ebb8fa6933516ffc",
        "4d6d57afd8c66f339ed7c8635fe2d37f8964c863561b88c170b6c3818409565b",
        "4d6d57afd8c66f339ed7c8635fe2d37f8964c863561b88c170b6c3818409565b",
        "6429fc26133489187fe86d19ac57ea192704b4996a5f2bf1ee404f89b93001e7",
        "c4889db148a7800619061099ce01e5a6040d66b36b8e6d5420ad50c9cfc7a162",
        "dc5c6c7629c437ebb5db6e6f247cc5982d72370193c6885909f73531ea48efc4",
        "5ac628148637d064bbbfe7e6918f00561ca0c10bfe65fd89e2a587cb4c8aa9f5",
        "437ff135a50c81157e0b9f558c80061358e52142bebe466f2e1e422a99ac75ab",
        "2131befde1a9f83e7fde6b943ea34f7c44e968444f9d7364028d1e6641035c21",
        "97cada2ce4bd14e8a60793dee0cb4615affe0826acbc86b68039f4d5fa0b4c5c",
        "58e6b83f08dab053c40c897ef27f144066b56833f2481171b31f9f5738486974",
        "4289ac2471351ae3ca636deb8bec2f9e23e75b5a02f20368c460b5917062da5a",
        "58e6b83f08dab053c40c897ef27f144066b56833f2481171b31f9f5738486974",
        "fdbe4f21673a7b766986b6e9d827d0e3eda22e4d5eba13e8ad3794f32e54ca12",
        "46d9cd3e763ae94f1f803480a4b65b10a5afb05af19f75072fd26436d4075d03",
        "0dfe98576d6eea7f73a4ecdb284073cfb1fbc22ad8aecc408d1659d5f719c840",
        "ad1fa7a29387835fa1e136d8228d3f85e5622e6997a36210c5735db9ffc24677",
        "954eabc7ad5fe3130e83b59111df0193c30706dc1fb692bfb127c1e5dfe45a8f",
        "36f0c051fb6c59f044ec00e511204639e10619773dc2678f074554027a9ba7e8",
        "240ca376dd7a5799068ce7dac4cf2a8e898b7d2c67c810436d25eb5619ab63ea",
        "99c764addcddfca551d0fd204907322ed9c8b3d8eba5588f4db3ec506d30ebc7",
        "616a50595e2560eef7b627079499023a79b2cf38598e5c52290c4205947e8ea3",
        "74461a6ed01b634de896303cc8a379836a883c4607e29481663f19a7c9f34dc3",
        "618c264366ad79584846fd7310542a6b7a50d5eb520c0b38961ad6ba0a4cd334",
        "0d556e89a70189cdae2c747065c9b74adff98faec4c8711e0d9f7cc50583616d",
        "3178d001dff577278313dcaaa233e1eebf8180fe0cf8b8b4264a6f83cd3e66b3",
        "255095e20424bf76689f69fe637543bae9e686d5041699f2727e1b74bb97cc24",
        "e4cf396a76c2d7a60bfa64bb53ce5be02bc2521e6bda1190103d31eed5237b59",
        "691aa9a2eb868cea840065e341b38a540b297f6859c3d4ef07aab44c5540c86e"
    };

    public static IReadOnlyList<string> Files { get; } = Pinned.Keys.ToArray();

    private readonly string _folder;

    public HkmpPackage()
        : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, FolderName))
    {
    }

    public HkmpPackage(string folder) => _folder = folder;

    public Stream Open(string fileName)
    {
        string path = Path.Combine(_folder, fileName);
        if (!File.Exists(path))
            throw new FileNotFoundException(Localizer.Get("error.hkmp.missing.payload", fileName, FolderName), path);
        if (Hashing.Sha256(path) != Pinned[fileName])
            throw new InvalidDataException(Localizer.Get("error.hkmp.tampered.payload", fileName));
        return File.OpenRead(path);
    }

    public string Sha256(string fileName) => Pinned[fileName];

    public bool IsPreviousBuild(string folder)
    {
        string hkmp = Path.Combine(folder, "HKMP.dll");
        string dependency = Path.Combine(folder, "BouncyCastle.Cryptography.dll");
        return File.Exists(hkmp) && File.Exists(dependency) &&
            PreviousBuilds.Contains(Hashing.Sha256(hkmp)) &&
            Hashing.Sha256(dependency) == Sha256("BouncyCastle.Cryptography.dll");
    }

    public bool IsInstalledIn(string hkmpFolder) =>
        Files.All(name =>
        {
            string path = Path.Combine(hkmpFolder, name);
            return File.Exists(path) && Hashing.Sha256(path) == Sha256(name);
        });
}
