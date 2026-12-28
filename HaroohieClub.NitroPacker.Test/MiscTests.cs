using System.Collections.Generic;
using System.IO;
using System.Linq;
using HaroohieClub.NitroPacker.Nitro.Card;
using HaroohieClub.NitroPacker.Nitro.Fs;

namespace HaroohieClub.NitroPacker.Test;

[TestFixture]
public class MiscTests
{
    private const string ProjectName = nameof(MiscTests);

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

    private static Rom GetRom(string romName)
    {
        return new(File.ReadAllBytes(Helpers.GetRomPath(romName)));
    }

    private static void AddFile(Rom rom, Dictionary<string, byte[]> files, string filePath, byte[] fileData)
    {
        rom.AddOrReplaceFile(filePath, fileData);
        files[$"/{filePath.TrimStart('/')}"] = fileData;
    }

    private static IEnumerable<string> GetArchiveFiles(NitroFsArchive archive, string directory = "/")
    {
        return archive.EnumerateFiles(directory, true)
            .Concat(archive.EnumerateDirectories(directory, true).SelectMany(d => GetArchiveFiles(archive, d)));
    }

    private static void ReverseDirectories(Rom rom)
    {
        List<DirectoryTableEntry> directoryTable = rom.FileNameTable.DirectoryTable;
        List<List<NameTableEntry>> nameTable = rom.FileNameTable.NameTable;
        directoryTable.Reverse(1, directoryTable.Count - 1);
        nameTable.Reverse(1, nameTable.Count - 1);

        foreach (NameTableEntry entry in nameTable.SelectMany(t => t).Where(e => e.Type == NameTableEntryType.Directory))
        {
            entry.DirectoryId = (ushort)(0xF000 + directoryTable.Count - (entry.DirectoryId & 0xFFF));
        }
        foreach (DirectoryTableEntry directory in directoryTable.Skip(1).Where(d => d.ParentId != 0xF000))
        {
            directory.ParentId = (ushort)(0xF000 + directoryTable.Count - (directory.ParentId & 0xFFF));
        }
    }

    private static void AssertFilesMatch(Rom rom, Dictionary<string, byte[]> files)
    {
        NitroFsArchive archive = rom.ToArchive();
        Assert.That(GetArchiveFiles(archive), Is.EquivalentTo(files.Keys));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(rom.FileData, Has.Count.EqualTo(files.Count));
            Assert.That(rom.Fat, Has.Count.EqualTo(files.Count));
            foreach (string file in files.Keys)
            {
                Assert.That(archive.GetFileData(file), Is.EqualTo(files[file]), file);
            }
        }
    }

    [Test]
    [TestCase("debug_nocash.nds", "fstest/newdir/test.txt")]
    [TestCase("dyn_libs_basic_demo.nds", "fstest/newdir/test.txt")]
    [TestCase("fs_nitrofs.nds", "fstest/newdir/test.txt")]
    [TestCase("debug_nocash.nds", "test.txt")]
    [TestCase("dyn_libs_basic_demo.nds", "test.txt")]
    [TestCase("fs_nitrofs.nds", "test.txt")]
    [TestCase("dyn_libs_basic_demo.nds", "dsl/test.txt")]
    [TestCase("fs_nitrofs.nds", "fstest/test.txt")]
    [TestCase("fs_nitrofs.nds", "fstest/d1/d1d1/test.txt")]
    [TestCase("fs_nitrofs.nds", "/fstest/d1/test.txt")]
    [TestCase("fs_nitrofs.nds", "/test.txt")]
    [TestCase("fs_nitrofs.nds", "fstest/テスト/テスト.txt")]
    [TestCase("fs_nitrofs.nds", "fstest/f1.txt")]
    public void Misc_AddFileToRom(string romName, string filePath)
    {
        Rom rom = GetRom(romName);
        Dictionary<string, byte[]> files = Helpers.GetRomFileData(romName);

        byte[] fileData = [.. "Bonjour, this is a test!"u8];
        AddFile(rom, files, filePath, fileData);

        AssertFilesMatch(rom, files);
        AssertFilesMatch(new(rom.Write()), files);
    }

    [Test]
    [TestCase("test.txt")]
    [TestCase("newdir/nested/test.txt")]
    [TestCase("fstest/test.txt")]
    [TestCase("fstest/newdir/test.txt")]
    [TestCase("fstest/d1/test.txt")]
    [TestCase("fstest/d1/d1d1/test.txt")]
    [TestCase("fstest/d1/d1d2/test.txt")]
    [TestCase("fstest/d1/d1f2.txt")]
    public void Misc_AddFileToRomWithUnorderedDirectories(string filePath)
    {
        Rom rom = GetRom("fs_nitrofs.nds");
        Dictionary<string, byte[]> files = Helpers.GetRomFileData("fs_nitrofs.nds");
        ReverseDirectories(rom);
        AssertFilesMatch(rom, files);

        AddFile(rom, files, filePath, [.. "Bonjour, this is a test!"u8]);

        AssertFilesMatch(rom, files);
        AssertFilesMatch(new(rom.Write()), files);
    }

    [Test]
    [TestCase("dyn_libs_basic_demo.nds", "empty", 0x10)]
    [TestCase("dyn_libs_basic_demo.nds", "dsl/calculator.dsl", 0)]
    [TestCase("fs_nitrofs.nds", "fstest/f1.txt", 1)]
    [TestCase("fs_nitrofs.nds", "/fstest/long_file.txt", 0x1234)]
    [TestCase("fs_nitrofs.nds", "fstest/d1/d1f2.txt", 0x200)]
    [TestCase("fs_nitrofs.nds", "fstest/d1/d1d2/d1d2f2.txt", 0x201)]
    public void Misc_ReplaceFileInRom(string romName, string filePath, int length)
    {
        Rom rom = GetRom(romName);
        Dictionary<string, byte[]> files = Helpers.GetRomFileData(romName);

        AddFile(rom, files, filePath, [.. Enumerable.Range(0, length).Select(i => (byte)i)]);

        AssertFilesMatch(rom, files);
        AssertFilesMatch(new(rom.Write()), files);
    }

    [Test]
    [TestCase("debug_nocash.nds")]
    [TestCase("dyn_libs_basic_demo.nds")]
    [TestCase("fs_nitrofs.nds")]
    public void Misc_AddMultipleFilesToRom(string romName)
    {
        string[] filePaths =
        [
            "newdir/nested/test1.txt",
            "test2.txt",
            "newdir/test3.txt",
            "fstest/test4.txt",
            "newdir/nested/test5.txt",
            "otherdir/nested/test6.txt",
            "fstest/d1/test7.txt",
            "test8.txt",
        ];
        Rom rom = GetRom(romName);
        Dictionary<string, byte[]> files = Helpers.GetRomFileData(romName);

        for (int i = 0; i < filePaths.Length; i++)
        {
            AddFile(rom, files, filePaths[i], [.. Enumerable.Repeat((byte)i, i)]);
        }

        AssertFilesMatch(rom, files);
        AssertFilesMatch(new(rom.Write()), files);
    }

    [Test]
    [TestCase("test.txt")]
    [TestCase("fstest/newdir/test.txt")]
    public void Misc_AddedFileCanBeReplaced(string filePath)
    {
        Rom rom = GetRom("fs_nitrofs.nds");
        Dictionary<string, byte[]> files = Helpers.GetRomFileData("fs_nitrofs.nds");

        AddFile(rom, files, filePath, [0x01, 0x02, 0x03]);
        AddFile(rom, files, filePath, [0x04, 0x05]);

        AssertFilesMatch(rom, files);
        AssertFilesMatch(new(rom.Write()), files);
    }

    [Test]
    public void Misc_AddManyDirectoriesToRom()
    {
        Rom rom = GetRom("fs_nitrofs.nds");
        Dictionary<string, byte[]> files = Helpers.GetRomFileData("fs_nitrofs.nds");

        for (int i = 0; i < 0x110; i++)
        {
            AddFile(rom, files, $"dir{i}/test.txt", [(byte)i, (byte)(i >> 8)]);
        }

        AssertFilesMatch(rom, files);
        AssertFilesMatch(new(rom.Write()), files);
    }

    [Test]
    [TestCase("debug_nocash.nds", "newdir/test.txt")]
    [TestCase("debug_nocash.nds", "newdir/nested/test.txt")]
    [TestCase("dyn_libs_basic_demo.nds", "newdir/nested/test.txt")]
    [TestCase("fs_nitrofs.nds", "newdir/nested/test.txt")]
    [TestCase("fs_nitrofs.nds", "fstest/newdir/test.txt")]
    public void Misc_AddedDirectoriesAreValid(string romName, string filePath)
    {
        Rom rom = GetRom(romName);
        rom.AddOrReplaceFile(filePath, [0x01]);

        List<DirectoryTableEntry> directoryTable = rom.FileNameTable.DirectoryTable;
        List<List<NameTableEntry>> nameTable = rom.FileNameTable.NameTable;
        Assert.That(nameTable, Has.Count.EqualTo(directoryTable.Count));
        using (Assert.EnterMultipleScope())
        {
            Assert.That(nameTable.SelectMany(t => t).Where(e => e.Type == NameTableEntryType.Directory).Select(e => (int)e.DirectoryId),
                Is.EquivalentTo(Enumerable.Range(0xF001, directoryTable.Count - 1)));
            for (int i = 0; i < nameTable.Count; i++)
            {
                foreach (NameTableEntry entry in nameTable[i].Where(e => e.Type == NameTableEntryType.Directory))
                {
                    Assert.That(directoryTable[entry.DirectoryId & 0xFFF].ParentId, Is.EqualTo(0xF000 + i), entry.Name);
                }
            }
        }
    }

    [Test]
    [TestCase("debug_nocash.nds", "newdir/nested/test.txt")]
    [TestCase("dyn_libs_basic_demo.nds", "dsl/test.txt")]
    [TestCase("fs_nitrofs.nds", "test.txt")]
    [TestCase("fs_nitrofs.nds", "fstest/newdir/test.txt")]
    public void Misc_AddedFileCanBeUnpackedAndPacked(string romName, string filePath)
    {
        Rom rom = GetRom(romName);
        Dictionary<string, byte[]> files = Helpers.GetRomFileData(romName);
        AddFile(rom, files, filePath, [.. "Bonjour, this is a test!"u8]);

        string romPath = Path.Combine(_testDirectory, "added.nds");
        string packedRomPath = Path.Combine(_testDirectory, "packed.nds");
        string projectDirectory = Path.Combine(_testDirectory, "project");
        File.WriteAllBytes(romPath, rom.Write());
        NdsProjectFile.Create(ProjectName, romPath, projectDirectory, includeFileOrder: true);
        NdsProjectFile.Pack(packedRomPath, Path.Combine(projectDirectory, $"{ProjectName}.json"));

        Assert.That(Helpers.GetUnpackedFiles(projectDirectory), Is.EquivalentTo(files.Keys));
        AssertFilesMatch(new(File.ReadAllBytes(packedRomPath)), files);
    }
}
