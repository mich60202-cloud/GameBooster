# 001 專案骨架 + 設定檔（Claude）
- 建立 GameBooster.sln、src/GameBooster.Core（net8.0）、src/GameBooster.App（net8.0-windows, WinForms, EnableWindowsTargeting）、tests/GameBooster.Core.Tests（xUnit）。
- Core/Config：`AppConfig`（Hotkey、GracefulTimeoutSeconds=3、CountdownSeconds=3、ProtectedNames、AlwaysKillNames、GameExes（List<string>）、RestoreOnExit=true、TrimMemory=true）、`ConfigStore.Load/Save`（%APPDATA%\GameBooster\config.json，不存在時寫入預設值）。
- 驗收：`dotnet build` 全部成功；ConfigStore 有讀寫往返測試。
