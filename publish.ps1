# Build a self-contained single-file GameBooster.exe into .\publish
dotnet publish src/GameBooster.App -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -o publish
