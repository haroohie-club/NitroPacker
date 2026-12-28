# NitroPacker

NitroPacker is a .NET library (and utility) for interacting with Nintendo DS ROMs, especially packing and unpacking them.
It is also capable of doing fairly complex ASM patching with the aid of clang/ninja for assembly/compilation.

Its primary functions:
* Unpack NDS ROMs to the on-disk filesystem, including all executable binaries, overlays, and the filesystem
* Pack an NDS ROM from files on disk
* Patch ARM9 and overlays with source code; this functionality is described in detail in the [main CLI readme](https://github.com/haroohie-club/NitroPacker/blob/main/README.md#asm-hacks)
* Interact with and modify NDS ROMs in memory

For more information, all methods and classes have XML/IntelliSense documentation for ease of use.

Logo designed by [Judy Cheng](https://cjudy.com).