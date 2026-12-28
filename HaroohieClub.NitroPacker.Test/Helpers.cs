using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace HaroohieClub.NitroPacker.Test;

public static class Helpers
{
    public const int ARM9_OFFSET = 0x20;
    public const int ARM9_SIZE = 0x2C;
    public const int ARM7_OFFSET = 0x30;
    public const int ARM7_SIZE = 0x3C;
    public const int FAT_OFFSET = 0x48;
    public const int FAT_SIZE = 0x4C;
    public const int BANNER_OFFSET = 0x68;
    public const int ARM9I_OFFSET = 0x1C0;
    public const int ARM9I_SIZE = 0x1CC;
    public const int ARM7I_OFFSET = 0x1D0;
    public const int ARM7I_SIZE = 0x1DC;
    public const int BANNER_LENGTH = 0x23C0;
    public const int BANNER_CRCS_END = 0x0A;
    public const int TWL_HEADER_LENGTH = 0x3000;

    public static readonly Dictionary<string, string[]> RomFiles = new()
    {
        { "debug_nocash.nds", [] },
        { "dyn_libs_basic_demo.nds", ["/empty", "/dsl/calculator.dsl"] },
        {
            "fs_nitrofs.nds",
            [
                "/fstest/f1.txt",
                "/fstest/f2.txt",
                "/fstest/long_file.txt",
                "/fstest/d1/d1f1.txt",
                "/fstest/d1/d1f2.txt",
                "/fstest/d1/d1f3.txt",
                "/fstest/d1/d1d1/d1d1f1.txt",
                "/fstest/d1/d1d2/d1d2f1.txt",
                "/fstest/d1/d1d2/d1d2f2.txt",
            ]
        },
    };

    public static string GetRomPath(string romName)
    {
        return Path.Combine(TestContext.CurrentContext.TestDirectory, "ROMs", romName);
    }

    public static string CreateTestDirectory()
    {
        return Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())).FullName;
    }

    public static int ReadInt(this byte[] data, int offset)
    {
        return BitConverter.ToInt32(data, offset);
    }

    public static byte[] GetSection(this byte[] rom, int offsetPosition, int sizePosition)
    {
        int offset = rom.ReadInt(offsetPosition);
        return rom[offset..(offset + rom.ReadInt(sizePosition))];
    }

    public static byte[] GetBanner(this byte[] rom)
    {
        int offset = rom.ReadInt(BANNER_OFFSET);
        return rom[offset..(offset + BANNER_LENGTH)];
    }

    public static ushort[] GetBannerCrcs(this byte[] banner)
    {
        return [.. Enumerable.Range(1, 4).Select(i => BitConverter.ToUInt16(banner, i * 2))];
    }

    public static byte[] GetTwlHeader(this byte[] rom)
    {
        int offset = rom.ReadInt(ARM9I_OFFSET);
        return rom[(offset - TWL_HEADER_LENGTH)..offset];
    }

    public static (int Start, int End)[] GetFat(this byte[] rom)
    {
        byte[] fat = rom.GetSection(FAT_OFFSET, FAT_SIZE);
        return [.. Enumerable.Range(0, fat.Length / 8).Select(i => (fat.ReadInt(i * 8), fat.ReadInt(i * 8 + 4)))];
    }

    public static Dictionary<string, byte[]> GetRomFileData(string romName)
    {
        byte[] rom = File.ReadAllBytes(GetRomPath(romName));
        return RomFiles[romName].Zip(rom.GetFat()).ToDictionary(f => f.First, f => rom[f.Second.Start..f.Second.End]);
    }

    public static ushort GetCrc16(byte[] data)
    {
        int crc = 0xFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xA001 : crc >> 1;
            }
        }
        return (ushort)crc;
    }

    public static string[] GetUnpackedFiles(string projectDirectory)
    {
        string dataDirectory = Path.Combine(projectDirectory, "data");
        return
        [
            .. Directory.EnumerateFiles(dataDirectory, "*", SearchOption.AllDirectories)
                .Select(f => $"/{Path.GetRelativePath(dataDirectory, f).Replace('\\', '/')}")
        ];
    }

    public static string GetUnpackedFilePath(string projectDirectory, string file)
    {
        return Path.Combine(projectDirectory, "data", file.TrimStart('/'));
    }
}
