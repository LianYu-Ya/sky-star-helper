namespace SkyBadge.Services;

/// <summary>
/// 冷却和持续时长来自 Sky-STAR-badges.docx。单位是秒。
/// null 表示文档里没有这项。0 表示无冷却，或效果马上结束。
/// </summary>
public static class BadgeTiming
{
    private static readonly Dictionary<string, (int? Cooldown, int? Duration)> Table = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SKY-PN-ST-ANC-DP"] = (1200, 0),
        ["SKY-PN-ST-POR-SI"] = (1200, 0),
        ["SKY-PN-ST-POR-SD"] = (1200, 0),
        ["SKY-PN-ST-ANC-ID"] = (1200, 0),
        ["SKY-PN-ST-ANC-GW"] = (1200, 0),
        ["SKY-PN-ST-ANC-VK"] = (1200, 0),
        ["SKY-PN-ST-POR-FA"] = (1200, 0),
        ["SKY-PN-ST-POR-HV"] = (1200, 0),
        ["SKY-PN-ST-ANC-HF"] = (1200, 0),
        ["SKY-PN-ST-ANC-HFS"] = (0, 1200),
        ["SKY-PN-ST-POR-HF"] = (1200, 0),
        ["SKY-PN-ST-ANC-VT"] = (1200, 0),
        ["SKY-PN-ST-POR-CP"] = (0, 0),
        ["SKY-PN-ST-TGC-LO"] = (43200, 300),
        ["SKY-PN-ST-MI-HH"] = (900, 600),
        ["SKY-PN-ST-MI-SH"] = (900, 600),
        ["SKY-PN-ST-COS-SS"] = (900, 600),
        ["SKY-PN-ST-COS-WH"] = (900, 600),
        ["SKY-PN-ST-CAP-BW"] = (900, 600),
        ["SKY-PN-ST-MAS-GF"] = (900, 600),
        ["SKY-PN-ST-CAP-FS"] = (900, 1800),
        ["SKY-PN-ST-CAP-DP"] = (900, 600),
        ["SKY-PN-ST-PRO-LT"] = (600, 1800),
        ["SKY-PN-ST-PRO-LB"] = (900, 600),
        ["SKY-PN-ST-PRO-LS"] = (900, 600),
        ["SKY-PN-ST-MAS-NY"] = (900, 600),
        ["SKY-PN-ST-MAS-FT"] = (900, 1800),
        ["SKY-PN-ST-HOL-SP"] = (0, 600),
        ["SKY-PN-ST-CAP-BM"] = (900, 1800),
        ["SKY-PN-ST-PRO-BT"] = (900, 1800),
        ["SKY-PN-ST-CAP-LS"] = (900, 600),
        ["SKY-PN-ST-CAP-LP"] = (900, 600),
        ["SKY-PN-ST-CAP-RD"] = (900, 600),
        ["SKY-PN-ST-MAS-RA"] = (900, 600),
        ["SKY-PN-ST-MI-RP"] = (900, 600),
        ["SKY-PN-ST-CAP-MB"] = (900, 600),
        ["SKY-PN-ST-CAP-EA"] = (900, 600),
        ["SKY-PN-ST-COS-WM-2021"] = (900, 600),
        ["SKY-PN-ST-BL-RB"] = (null, null),
        ["SKY-PN-ST-BL-HT"] = (900, 1200),
        ["SKY-PN-ST-BL-ST"] = (900, 1200),
        ["SKY-PN-ST-BL-RP"] = (900, 1200),
        ["SKY-PN-ST-MAS-CB"] = (900, 600),
        ["SKY-KC-ST-BL-GR"] = (900, 1200),
        ["SKY-PN-ST-SUM-SP"] = (0, 0),
        ["SKY-PN-ST-SUM-SF"] = (0, 0),
        ["SKY-PN-ST-SUM-WB"] = (0, 0),
        ["SKY-PN-ST-CRE-NT"] = (0, 0),
        ["SKY-PN-ST-SUM-PPB"] = (0, 0),
        ["SKY-PN-ST-CNT-YI"] = (0, 1200),
        ["SKY-PN-ST-SUM-DF"] = (60, 0),
        ["SKY-PN-ST-SUM-HM"] = (0, 0),
        ["SKY-PN-ST-CAP-BP"] = (0, 0),
        ["SKY-PN-ST-CRE-FC-2021"] = (60, 0),
        ["SKY-PN-ST-CRE-MA"] = (60, 0),
    };

    public static bool TryGet(string? sku, out int? cooldown, out int? duration)
    {
        cooldown = null;
        duration = null;
        if (string.IsNullOrWhiteSpace(sku) || !Table.TryGetValue(sku, out var row)) return false;
        cooldown = row.Cooldown;
        duration = row.Duration;
        return true;
    }
}
