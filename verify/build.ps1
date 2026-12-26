param([string]$Name = "bizharness")
$csc = $env:CONTRA_CSC ?? "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$root = (Resolve-Path "$PSScriptRoot\..").Path
$dll = "$($env:CONTRA_THIRD_PARTY ?? "$root\third_party")\bizhawk\dll"
New-Item -ItemType Directory -Force "$root\work" | Out-Null
& $csc /nologo /platform:x64 /optimize+ /out:"$root\work\$Name.exe" /r:"$dll\BizHawk.Emulation.Common.dll" /r:"$dll\BizHawk.Emulation.Cores.dll" /r:"$dll\BizHawk.Common.dll" /r:"$dll\System.Memory.dll" /r:System.Drawing.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:netstandard.dll "$PSScriptRoot\Harness.cs"
