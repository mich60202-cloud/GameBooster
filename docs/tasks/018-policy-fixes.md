# 018 保護規則修正
- 移除「GameBooster 上層程式」保護（從 Chrome 下載列開啟時 Chrome 會被保留）；只保護自己。上層程式被關閉不會影響 GameBooster。
- 使用者保護清單中的程式，其子程式也受保護（例如啟動器的內嵌瀏覽器）；系統關鍵程式不往下傳遞。
- 預設保護清單加入 HoYoPlay（HYP、HYPHelper、HoYoPlay）；舊設定檔透過 ConfigVersion 自動補上新預設值。
