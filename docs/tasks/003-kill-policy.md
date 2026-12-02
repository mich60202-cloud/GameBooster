# 003 KillPolicy 分類規則（Claude）
- 依 ARCHITECTURE.md §5 的順序實作 Protected / Game / Target 分類，每筆附上原因字串。
- 遊戲：名稱或完整路徑符合 GameExes 的行程，以及它們的所有子孫行程。
- 名稱比對不分大小寫、可帶或不帶 .exe。
- 驗收：單元測試涵蓋每一條規則、遊戲行程樹、自身父鏈、AlwaysKill 不可覆蓋系統保護。
