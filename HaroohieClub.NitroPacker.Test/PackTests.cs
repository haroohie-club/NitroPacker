using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using HaroohieClub.NitroPacker.Nitro.Card;
using HaroohieClub.NitroPacker.Nitro.Fs;

namespace HaroohieClub.NitroPacker.Test;

[TestFixture]
public class PackTests
{
    private const string ProjectName = nameof(PackTests);
    private const int ModuleParamsOffset = 0x1000;
    private const int CompressedStaticEndOffset = ModuleParamsOffset + 0x14;
    private const int NitroCodeOffset = ModuleParamsOffset + 0x1C;

    private string _testDirectory;
    private string _projectDirectory;
    private string _projectPath;
    private string _outputRomPath;

    [SetUp]
    public void Setup()
    {
        _testDirectory = Helpers.CreateTestDirectory();
        _projectDirectory = Path.Combine(_testDirectory, "project");
        _projectPath = Path.Combine(_projectDirectory, $"{ProjectName}.json");
        _outputRomPath = Path.Combine(_testDirectory, "output.nds");
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, true);
        }
    }

    private void UnpackRom(string romName, bool includeFileOrder = false)
    {
        NdsProjectFile.Create(ProjectName, Helpers.GetRomPath(romName), _projectDirectory, includeFileOrder: includeFileOrder);
    }

    private byte[] PackRom(bool compressArm9 = false)
    {
        NdsProjectFile.Pack(_outputRomPath, _projectPath, compressArm9);
        return File.ReadAllBytes(_outputRomPath);
    }

    private byte[] AddModuleParams()
    {
        string arm9Path = Path.Combine(_projectDirectory, "arm9.bin");
        byte[] arm9 = File.ReadAllBytes(arm9Path);
        Array.Clear(arm9, ModuleParamsOffset, NitroCodeOffset - ModuleParamsOffset);
        byte[] nitroCode = [0x21, 0x06, 0xC0, 0xDE, 0xDE, 0xC0, 0x06, 0x21];
        nitroCode.CopyTo(arm9, NitroCodeOffset);
        File.WriteAllBytes(arm9Path, arm9);
        return arm9;
    }

    [Test]
    public void Pack_BinariesMatchOriginalRom(
        [Values("debug_nocash.nds", "dyn_libs_basic_demo.nds", "fs_nitrofs.nds")] string romName,
        [Values] bool includeFileOrder)
    {
        byte[] originalRom = File.ReadAllBytes(Helpers.GetRomPath(romName));
        UnpackRom(romName, includeFileOrder);
        byte[] packedRom = PackRom();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(packedRom.GetSection(Helpers.ARM9_OFFSET, Helpers.ARM9_SIZE),
                Is.EqualTo(originalRom.GetSection(Helpers.ARM9_OFFSET, Helpers.ARM9_SIZE)));
            Assert.That(packedRom.GetSection(Helpers.ARM7_OFFSET, Helpers.ARM7_SIZE),
                Is.EqualTo(originalRom.GetSection(Helpers.ARM7_OFFSET, Helpers.ARM7_SIZE)));
            Assert.That(packedRom.GetSection(Helpers.ARM9I_OFFSET, Helpers.ARM9I_SIZE),
                Is.EqualTo(originalRom.GetSection(Helpers.ARM9I_OFFSET, Helpers.ARM9I_SIZE)));
            Assert.That(packedRom.GetSection(Helpers.ARM7I_OFFSET, Helpers.ARM7I_SIZE),
                Is.EqualTo(originalRom.GetSection(Helpers.ARM7I_OFFSET, Helpers.ARM7I_SIZE)));
            Assert.That(packedRom.GetTwlHeader(), Is.EqualTo(originalRom.GetTwlHeader()));
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Pack_BannerMatchesOriginalRom(string romName)
    {
        byte[] originalBanner = File.ReadAllBytes(Helpers.GetRomPath(romName)).GetBanner();
        UnpackRom(romName);
        byte[] packedBanner = PackRom().GetBanner();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(packedBanner.GetBannerCrcs(), Is.EqualTo(originalBanner.GetBannerCrcs()));
            Assert.That(packedBanner[Helpers.BANNER_CRCS_END..], Is.EqualTo(originalBanner[Helpers.BANNER_CRCS_END..]));
        }
    }

    [Test]
    public void Pack_FilesMatchOriginalRom(
        [Values("debug_nocash.nds", "dyn_libs_basic_demo.nds", "fs_nitrofs.nds")] string romName,
        [Values] bool includeFileOrder)
    {
        byte[] originalRom = File.ReadAllBytes(Helpers.GetRomPath(romName));
        string[] files = Helpers.RomFiles[romName];
        (int Start, int End)[] fat = originalRom.GetFat();
        UnpackRom(romName, includeFileOrder);
        byte[] packedRom = PackRom();

        NitroFsArchive archive = new Rom(packedRom).ToArchive();
        Assert.That(packedRom.GetFat(), Has.Length.EqualTo(files.Length));
        using (Assert.EnterMultipleScope())
        {
            for (int i = 0; i < files.Length; i++)
            {
                Assert.That(archive.GetFileData(files[i]), Is.EqualTo(originalRom[fat[i].Start..fat[i].End]), files[i]);
            }
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Pack_HeaderIsValid(string romName)
    {
        byte[] originalRom = File.ReadAllBytes(Helpers.GetRomPath(romName));
        UnpackRom(romName);
        byte[] packedRom = PackRom();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(packedRom[..0x14], Is.EqualTo(originalRom[..0x14]));
            Assert.That(packedRom[0x24..0x2C], Is.EqualTo(originalRom[0x24..0x2C]));
            Assert.That(packedRom[0x34..0x3C], Is.EqualTo(originalRom[0x34..0x3C]));
            Assert.That(packedRom[0xC0..0x15E], Is.EqualTo(originalRom[0xC0..0x15E]));
            Assert.That(BitConverter.ToUInt16(packedRom, 0x15E), Is.EqualTo(Helpers.GetCrc16(packedRom[..0x15E])));
            Assert.That(0x20000 << packedRom[0x14], Is.GreaterThanOrEqualTo(packedRom.Length));
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    public void Pack_RepackedRomIsIdentical(string romName)
    {
        UnpackRom(romName, includeFileOrder: true);
        byte[] packedRom = PackRom();

        string repackDirectory = Path.Combine(_testDirectory, "repack");
        string repackedRomPath = Path.Combine(_testDirectory, "repacked.nds");
        NdsProjectFile.Create(ProjectName, _outputRomPath, repackDirectory, includeFileOrder: true);
        NdsProjectFile.Pack(repackedRomPath, Path.Combine(repackDirectory, $"{ProjectName}.json"));

        Assert.That(File.ReadAllBytes(repackedRomPath), Is.EqualTo(packedRom));
    }

    [Test]
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(0x1234)]
    public void Pack_FileCanBeReplaced(int length)
    {
        const string replacedFile = "/fstest/d1/d1f2.txt";
        byte[] replacement = Enumerable.Range(0, length).Select(i => (byte)i).ToArray();
        UnpackRom("fs_nitrofs.nds");
        File.WriteAllBytes(Helpers.GetUnpackedFilePath(_projectDirectory, replacedFile), replacement);

        NitroFsArchive archive = new Rom(PackRom()).ToArchive();
        using (Assert.EnterMultipleScope())
        {
            foreach (string file in Helpers.RomFiles["fs_nitrofs.nds"])
            {
                Assert.That(archive.GetFileData(file),
                    Is.EqualTo(File.ReadAllBytes(Helpers.GetUnpackedFilePath(_projectDirectory, file))), file);
            }
        }
    }

    [Test]
    [TestCase("debug_nocash.nds", "/added.bin")]
    [TestCase("debug_nocash.nds", "/added/added.bin")]
    [TestCase("fs_nitrofs.nds", "/fstest/d1/added.bin")]
    [TestCase("fs_nitrofs.nds", "/added/nested/added.bin")]
    public void Pack_FileCanBeAdded(string romName, string addedFile)
    {
        byte[] addedData = [0x01, 0x02, 0x03, 0x04, 0x05];
        UnpackRom(romName);
        string addedPath = Helpers.GetUnpackedFilePath(_projectDirectory, addedFile);
        Directory.CreateDirectory(Path.GetDirectoryName(addedPath)!);
        File.WriteAllBytes(addedPath, addedData);

        byte[] packedRom = PackRom();
        NitroFsArchive archive = new Rom(packedRom).ToArchive();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(packedRom.GetFat(), Has.Length.EqualTo(Helpers.RomFiles[romName].Length + 1));
            Assert.That(archive.GetFileData(addedFile), Is.EqualTo(addedData));
            foreach (string file in Helpers.RomFiles[romName])
            {
                Assert.That(archive.GetFileData(file),
                    Is.EqualTo(File.ReadAllBytes(Helpers.GetUnpackedFilePath(_projectDirectory, file))), file);
            }
        }
    }

    [Test]
    public void Pack_FileCanBeRemoved()
    {
        const string removedFile = "/fstest/f2.txt";
        string[] files = Helpers.RomFiles["fs_nitrofs.nds"];
        UnpackRom("fs_nitrofs.nds");
        File.Delete(Helpers.GetUnpackedFilePath(_projectDirectory, removedFile));

        byte[] packedRom = PackRom();
        NitroFsArchive archive = new Rom(packedRom).ToArchive();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(packedRom.GetFat(), Has.Length.EqualTo(files.Length - 1));
            Assert.That(archive.ExistsFile(removedFile), Is.False);
            foreach (string file in files.Where(f => f != removedFile))
            {
                Assert.That(archive.GetFileData(file),
                    Is.EqualTo(File.ReadAllBytes(Helpers.GetUnpackedFilePath(_projectDirectory, file))), file);
            }
        }
    }

    [Test]
    public void Pack_FileOrderIsRespected()
    {
        UnpackRom("fs_nitrofs.nds", includeFileOrder: true);
        NdsProjectFile project = NdsProjectFile.Deserialize(_projectPath);
        string[] reversedFiles = project.RomInfo.NameEntryWithFatEntries.Select(e => e.Path).Reverse().ToArray();
        foreach (NameEntryWithFatEntry entry in project.RomInfo.NameEntryWithFatEntries)
        {
            entry.FatOffset = (uint)Array.IndexOf(reversedFiles, entry.Path);
        }
        File.WriteAllText(_projectPath, JsonSerializer.Serialize(project));
        PackRom();

        string repackDirectory = Path.Combine(_testDirectory, "repack");
        NdsProjectFile.Create(ProjectName, _outputRomPath, repackDirectory, includeFileOrder: true);
        NdsProjectFile packedProject = NdsProjectFile.Deserialize(Path.Combine(repackDirectory, $"{ProjectName}.json"));
        Assert.That(packedProject.RomInfo.NameEntryWithFatEntries.OrderBy(e => e.FatOffset).Select(e => e.Path),
            Is.EqualTo(reversedFiles));
    }

    [Test]
    public void Pack_AddedFileWithFileOrderThrows()
    {
        UnpackRom("fs_nitrofs.nds", includeFileOrder: true);
        File.WriteAllBytes(Helpers.GetUnpackedFilePath(_projectDirectory, "/added.bin"), [0x01]);

        Assert.That(() => PackRom(), Throws.InvalidOperationException);
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Pack_Arm9CanBeCompressed(string romName)
    {
        UnpackRom(romName);
        byte[] arm9 = AddModuleParams();
        byte[] packedRom = PackRom(compressArm9: true);
        byte[] packedArm9 = packedRom.GetSection(Helpers.ARM9_OFFSET, Helpers.ARM9_SIZE);

        string compressedDirectory = Path.Combine(_testDirectory, "compressed");
        string decompressedDirectory = Path.Combine(_testDirectory, "decompressed");
        NdsProjectFile.Create(ProjectName, _outputRomPath, compressedDirectory);
        NdsProjectFile.Create(ProjectName, _outputRomPath, decompressedDirectory, decompressArm9: true);

        int compressedStaticEnd = packedRom.ReadInt(0x28) + packedArm9.Length;
        BitConverter.GetBytes(compressedStaticEnd).CopyTo(arm9, CompressedStaticEndOffset);
        using (Assert.EnterMultipleScope())
        {
            Assert.That(packedArm9, Has.Length.LessThan(arm9.Length));
            Assert.That(packedArm9.ReadInt(CompressedStaticEndOffset), Is.EqualTo(compressedStaticEnd));
            Assert.That(File.ReadAllBytes(Path.Combine(compressedDirectory, "arm9.bin")), Is.EqualTo(packedArm9));
            Assert.That(File.ReadAllBytes(Path.Combine(decompressedDirectory, "arm9.bin")), Is.EqualTo(arm9));
        }
    }

    [Test]
    public void Pack_MissingDataDirectoryThrows()
    {
        UnpackRom("fs_nitrofs.nds");
        Directory.Delete(Path.Combine(_projectDirectory, "data"), true);

        Assert.That(() => PackRom(), Throws.InstanceOf<DirectoryNotFoundException>());
    }
}
