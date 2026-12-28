using System.IO;
using System.Linq;
using HaroohieClub.NitroPacker.Nitro.Card;

namespace HaroohieClub.NitroPacker.Test;

[TestFixture]
public class UnpackTests
{
    private const string ProjectName = nameof(UnpackTests);

    private string _testDirectory;

    [SetUp]
    public void Setup()
    {
        _testDirectory = Helpers.CreateTestDirectory();
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_testDirectory))
        {
            Directory.Delete(_testDirectory, true);
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Unpack_BinariesMatchRom(string romName)
    {
        byte[] rom = File.ReadAllBytes(Helpers.GetRomPath(romName));
        NdsProjectFile.Create(ProjectName, Helpers.GetRomPath(romName), _testDirectory);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(File.ReadAllBytes(Path.Combine(_testDirectory, "arm9.bin")),
                Is.EqualTo(rom.GetSection(Helpers.ARM9_OFFSET, Helpers.ARM9_SIZE)));
            Assert.That(File.ReadAllBytes(Path.Combine(_testDirectory, "arm7.bin")),
                Is.EqualTo(rom.GetSection(Helpers.ARM7_OFFSET, Helpers.ARM7_SIZE)));
            Assert.That(File.ReadAllBytes(Path.Combine(_testDirectory, "arm9i.bin")),
                Is.EqualTo(rom.GetSection(Helpers.ARM9I_OFFSET, Helpers.ARM9I_SIZE)));
            Assert.That(File.ReadAllBytes(Path.Combine(_testDirectory, "arm7i.bin")),
                Is.EqualTo(rom.GetSection(Helpers.ARM7I_OFFSET, Helpers.ARM7I_SIZE)));
            Assert.That(File.ReadAllBytes(Path.Combine(_testDirectory, "twlheader.bin")), Is.EqualTo(rom.GetTwlHeader()));
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Unpack_BannerMatchesRom(string romName)
    {
        byte[] banner = File.ReadAllBytes(Helpers.GetRomPath(romName)).GetBanner();
        NdsProjectFile.Create(ProjectName, Helpers.GetRomPath(romName), _testDirectory);

        byte[] unpackedBanner = File.ReadAllBytes(Path.Combine(_testDirectory, "banner.bin"));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(unpackedBanner.GetBannerCrcs(), Is.EqualTo(banner.GetBannerCrcs()));
            Assert.That(unpackedBanner[Helpers.BANNER_CRCS_END..], Is.EqualTo(banner[Helpers.BANNER_CRCS_END..]));
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Unpack_FilesMatchRom(string romName)
    {
        byte[] rom = File.ReadAllBytes(Helpers.GetRomPath(romName));
        string[] files = Helpers.RomFiles[romName];
        (int Start, int End)[] fat = rom.GetFat();
        NdsProjectFile.Create(ProjectName, Helpers.GetRomPath(romName), _testDirectory);

        Assert.That(Helpers.GetUnpackedFiles(_testDirectory), Is.EquivalentTo(files));
        using (Assert.EnterMultipleScope())
        {
            for (int i = 0; i < files.Length; i++)
            {
                Assert.That(File.ReadAllBytes(Helpers.GetUnpackedFilePath(_testDirectory, files[i])),
                    Is.EqualTo(rom[fat[i].Start..fat[i].End]), files[i]);
            }
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Unpack_MissingSectionsAreNotCreated(string romName)
    {
        NdsProjectFile.Create(ProjectName, Helpers.GetRomPath(romName), _testDirectory);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Path.Combine(_testDirectory, "digest_sector_hashtable.bin"), Does.Not.Exist);
            Assert.That(Path.Combine(_testDirectory, "digest_block_hashtable.bin"), Does.Not.Exist);
            Assert.That(Path.Combine(_testDirectory, "dsiware-extra.bin"), Does.Not.Exist);
            Assert.That(Directory.GetFiles(Path.Combine(_testDirectory, "overlay")), Is.Empty);
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Unpack_ProjectFileMatchesRom(string romName)
    {
        byte[] rom = File.ReadAllBytes(Helpers.GetRomPath(romName));
        NdsProjectFile.Create(ProjectName, Helpers.GetRomPath(romName), _testDirectory);

        NdsProjectFile project = NdsProjectFile.Deserialize(Path.Combine(_testDirectory, $"{ProjectName}.json"));
        using MemoryStream headerStream = new();
        project.RomInfo.Header.Write(new(headerStream));
        byte[] header = headerStream.ToArray();
        using (Assert.EnterMultipleScope())
        {
            Assert.That(header[..0x20], Is.EqualTo(rom[..0x20]));
            Assert.That(header[0x24..0x2C], Is.EqualTo(rom[0x24..0x2C]));
            Assert.That(header[0x34..0x3C], Is.EqualTo(rom[0x34..0x3C]));
            Assert.That(header[0x60..0x15E], Is.EqualTo(rom[0x60..0x15E]));
            Assert.That(header[0x180..], Is.EqualTo(rom[0x180..header.Length]));
            Assert.That(project.RomInfo.ARM9Ovt, Is.Empty);
            Assert.That(project.RomInfo.ARM7Ovt, Is.Empty);
            Assert.That(project.RomInfo.NameEntryWithFatEntries, Is.Null);
        }
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Unpack_FileOrderCanBeIncluded(string romName)
    {
        byte[] rom = File.ReadAllBytes(Helpers.GetRomPath(romName));
        NdsProjectFile.Create(ProjectName, Helpers.GetRomPath(romName), _testDirectory, includeFileOrder: true);

        NdsProjectFile project = NdsProjectFile.Deserialize(Path.Combine(_testDirectory, $"{ProjectName}.json"));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(project.RomInfo.NameEntryWithFatEntries.Select(e => e.Path),
                Is.EqualTo(Helpers.RomFiles[romName]));
            Assert.That(project.RomInfo.NameEntryWithFatEntries.Select(e => e.FatOffset),
                Is.EqualTo(rom.GetFat().Select(f => f.Start)));
        }
    }

    [Test]
    public void Unpack_RomObjectMatchesRomPath()
    {
        string pathDirectory = Path.Combine(_testDirectory, "path");
        string objectDirectory = Path.Combine(_testDirectory, "object");
        string romPath = Helpers.GetRomPath("fs_nitrofs.nds");
        NdsProjectFile.Create(ProjectName, romPath, pathDirectory);
        NdsProjectFile.Create(ProjectName, new Rom(File.ReadAllBytes(romPath)), objectDirectory);

        string[] files = Directory.GetFiles(pathDirectory, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(pathDirectory, f)).ToArray();
        Assert.That(Directory.GetFiles(objectDirectory, "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath(objectDirectory, f)), Is.EquivalentTo(files));
        using (Assert.EnterMultipleScope())
        {
            foreach (string file in files)
            {
                Assert.That(File.ReadAllBytes(Path.Combine(objectDirectory, file)),
                    Is.EqualTo(File.ReadAllBytes(Path.Combine(pathDirectory, file))), file);
            }
        }
    }

    [Test]
    public void Unpack_MissingRomThrows()
    {
        Assert.That(() => NdsProjectFile.Create(ProjectName, Path.Combine(_testDirectory, "missing.nds"), _testDirectory),
            Throws.InstanceOf<FileNotFoundException>());
    }
}
