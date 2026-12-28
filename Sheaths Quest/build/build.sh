# Builds Sheaths.dll for the Quest game: bash build.sh <folder with the Quest game's libraries (questdlls)> <folder of the .NET 10 SDK>
cd "$(dirname "$0")/.."; Q="$1"; D="$2"; N="C:/Program Files/dotnet/packs/Microsoft.NETCore.App.Ref/8.0.34/ref/net8.0"
{ echo '-nologo -nostdlib -target:library -unsafe -optimize+ -langversion:latest -out:Sheaths.dll -resource:sheaths.bin,sheaths'; for f in "$N"/*.dll "$Q"/*.dll; do echo "-r:\"$f\""; done; } > build/refs.rsp
"$D/dotnet.exe" "$D"/sdk/*/Roslyn/bincore/csc.dll -noconfig @build/refs.rsp -nowarn:CS1701,CS1702,CS0618 *.cs && ls -la Sheaths.dll
