namespace SkyBadge.Services;

/// <summary>
/// SKU 与中文名来自《徽章信息》文档（2026-12-10），并保留更早的 SKU。
/// </summary>
public static class BadgeCatalog
{
    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["SKY-AC-JS-CRE-MIS"] = "光之鲲鹏首饰套装",
        ["SKY-AC-KC-MA-4YR"] = "四周年鲲鹏钥匙扣",
        ["SKY-AP-HAT-WL-BK"] = "光之翼棒球帽",
        ["SKY-AP-HO-TGCI-BKLG"] = "TGC卫衣 I",
        ["SKY-AP-HO-TGCI-BKMD"] = "TGC卫衣 I",
        ["SKY-AP-HO-TGCI-BKSM"] = "TGC卫衣 I",
        ["SKY-AP-HO-TGCI-BKXL"] = "TGC卫衣 I",
        ["SKY-AP-HO-TGCI-BKXXL"] = "TGC卫衣 I",
        ["SKY-AP-ST-SF-WF"] = "冬季宴会围巾",
        ["SKY-AP-TS-DGP-BKLG"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-BKMD"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-BKSM"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-BKXL"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-BKXXL"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-GYLG"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-GYMD"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-GYSM"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-GYXL"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-GYXXL"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-WHLG"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-WHMD"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-WHSM"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-WHXL"] = "冥龙口袋T恤",
        ["SKY-AP-TS-DGP-WHXXL"] = "冥龙口袋T恤",
        ["SKY-BK-ST-FS-PUB"] = "光遇立体绘本",
        ["SKY-BK-ST-HOL-ART"] = "光遇美术设定集 II",
        ["SKY-BK-ST-PRO-ART"] = "光遇美术设定集",
        ["SKY-FG-ST-COB-LPP1"] = "小王子手办",
        ["SKY-FG-ST-KD-TBD"] = "光之子手办",
        ["SKY-FG-ST-KD-TGC"] = "光之子手办-TGC特别款",
        ["SKY-FG-ST-PRO-FG-1"] = "光之子手办",
        ["SKY-FG-ST-PRO-FG-SF1"] = "光之子手办2022特别款",
        ["SKY-HM-PL-CB-15-2022"] = "螃蟹毛绒玩具",
        ["SKY-HM-PL-DD-TBD"] = "冥龙毛绒玩具",
        ["SKY-HM-PL-KD-LO"] = "光之子毛绒玩具-小奥款",
        ["SKY-HM-PL-MA-10"] = "鲲鹏毛绒玩具（26cm）",
        ["SKY-HM-PL-SC1-15-2022"] = "特别款I螃蟹毛绒玩具",
        ["SKY-HM-PL-SC2-15"] = "特别款II螃蟹毛绒玩具",
        ["SKY-KC-SP-PL-MW"] = "魔法巫师毛绒钥匙扣",
        ["SKY-KC-ST-ANC-BH"] = "熊抱雪人毛绒钥匙扣挂饰",
        ["SKY-KC-ST-BL-GR"] = "长大成人魔法徽章",
        ["SKY-KC-ST-CB-6"] = "毛绒螃蟹别针钥匙扣经典款",
        ["SKY-KC-ST-CB-AC"] = "生气螃蟹毛绒钥匙扣挂饰",
        ["SKY-KC-ST-CD-24Q3"] = "毛绒钥匙扣",
        ["SKY-KC-ST-COB-AI"] = "光之爱钥匙扣",
        ["SKY-KC-ST-COB-AI-2022"] = "光之爱钥匙扣",
        ["SKY-KC-ST-COB-AU"] = "欧若拉钥匙扣",
        ["SKY-KC-ST-COB-MM"] = "姆明毛绒钥匙扣挂饰",
        ["SKY-KC-ST-COS-FH"] = "年年有鱼毛绒钥匙扣",
        ["SKY-KC-ST-CRE-DD"] = "冥龙毛绒钥匙扣挂饰-特别款",
        ["SKY-KC-ST-CRE-MNT"] = "海牛毛绒钥匙扣挂饰",
        ["SKY-KC-ST-HOL-CC"] = "公主抱钥匙扣挂饰",
        ["SKY-KC-ST-LPP-TF"] = "狐狸毛绒别针钥匙扣挂饰",
        ["SKY-KC-ST-MS-SL"] = "毛绒钥匙扣",
        ["SKY-KC-ST-PL-LC"] = "年年有鱼毛绒钥匙扣",
        ["SKY-KC-ST-RB-6"] = "毛绒兔子别针钥匙扣",
        ["SKY-KC-ST-RB-BU"] = "兔子毛绒钥匙扣挂饰",
        ["SKY-KC-ST-SC1-6"] = "毛绒螃蟹别针钥匙扣特别款",
        ["SKY-KC-ST-SUM-BC"] = "螃蟹钥匙扣",
        ["SKY-KC-ST-SUM-DD"] = "冥龙钥匙扣",
        ["SKY-KC-ST-SUM-MS"] = "流星雨钥匙扣挂饰",
        ["SKY-PL-ST-ANC-BH"] = "熊抱雪人毛绒玩具",
        ["SKY-PL-ST-ANC-BHHS"] = "雪人毛绒玩具右臂发型",
        ["SKY-PL-ST-ANC-BHOF"] = "雪人毛绒玩具左臂裤子",
        ["SKY-PL-ST-COB-AU1"] = "欧若拉之翼斗篷",
        ["SKY-PL-ST-COB-AU2"] = "欧若拉人声乐器",
        ["SKY-PL-ST-CRE-DE"] = "Sky小鹿毛绒玩具",
        ["SKY-PL-ST-CRE-LO"] = "小奥毛绒玩具",
        ["SKY-PL-ST-CRE-MF"] = "恶作剧皮皮猫毛绒玩具",
        ["SKY-PL-ST-CRE-MNT"] = "海牛毛绒玩具",
        ["SKY-PL-ST-HOL-SF"] = "冬季宴会围巾娃娃",
        ["SKY-PL-ST-LO-BR"] = "小奥钥匙扣",
        ["SKY-PL-ST-LO-SC"] = "小奥毛绒玩具-特别款",
        ["SKY-PL-ST-MA-38"] = "鲲鹏毛绒玩具",
        ["SKY-PN-BP-COB-FS1"] = "Sky x Moomin 光栅纽扣徽章 — 友谊 I",
        ["SKY-PN-BP-COB-FS2"] = "Sky x Moomin 光栅纽扣徽章 — 友谊 II",
        ["SKY-PN-ST-ANC-DP"] = "云野先祖徽章",
        ["SKY-PN-ST-ANC-GW"] = "暮土先祖徽章",
        ["SKY-PN-ST-ANC-HF"] = "雨林先祖徽章",
        ["SKY-PN-ST-ANC-HFS"] = "雨林先祖徽章-特别款 Ⅰ",
        ["SKY-PN-ST-ANC-ID"] = "晨岛先祖徽章",
        ["SKY-PN-ST-ANC-VK"] = "禁阁先祖徽章",
        ["SKY-PN-ST-ANC-VT"] = "霞谷先祖徽章",
        ["SKY-PN-ST-BL-CB"] = "幻彩蝴蝶徽章",
        ["SKY-PN-ST-BL-HS"] = "大只佬魔法徽章",
        ["SKY-PN-ST-BL-HT"] = "大只佬和小不点魔法徽章",
        ["SKY-PN-ST-BL-RB"] = "兔子魔法徽章",
        ["SKY-PN-ST-BL-RP"] = "玫瑰花径徽章",
        ["SKY-PN-ST-BL-ST"] = "星星步尘魔法徽章",
        ["SKY-PN-ST-BL-TS"] = "小不点魔法徽章",
        ["SKY-PN-ST-CAP-BM"] = "花憩斗篷徽章",
        ["SKY-PN-ST-CAP-BP"] = "花憩徽章",
        ["SKY-PN-ST-CAP-BW"] = "归属白斗篷徽章",
        ["SKY-PN-ST-CAP-DP"] = "梦想邮差斗篷徽章",
        ["SKY-PN-ST-CAP-EA"] = "魔法术士斗篷徽章",
        ["SKY-PN-ST-CAP-FS"] = "暖冬瑞雪斗篷徽章",
        ["SKY-PN-ST-CAP-LP"] = "追光花瓣斗篷徽章",
        ["SKY-PN-ST-CAP-LS"] = "追光者斗篷徽章",
        ["SKY-PN-ST-CAP-MB"] = "鬼蝠斗篷徽章",
        ["SKY-PN-ST-CAP-ON-2021"] = "海洋斗篷徽章",
        ["SKY-PN-ST-CAP-RD"] = "音韵导演斗篷徽章",
        ["SKY-PN-ST-CNT-YI"] = "你我成双徽章",
        ["SKY-PN-ST-CNT-YIL"] = "你我成双徽章(竖琴款)",
        ["SKY-PN-ST-CNT-YIR"] = "你我成双徽章(麻花款)",
        ["SKY-PN-ST-COS-SS"] = "圣岛太阳镜徽章",
        ["SKY-PN-ST-COS-WH"] = "女巫帽徽章",
        ["SKY-PN-ST-COS-WM"] = "鼹鼠面具徽章",
        ["SKY-PN-ST-COS-WM-2021"] = "鼬鼠面具徽章",
        ["SKY-PN-ST-CRE-DG"] = "冥龙徽章",
        ["SKY-PN-ST-CRE-FC"] = "倒立暗蟹徽章",
        ["SKY-PN-ST-CRE-FC-2021"] = "倒立暗蟹徽章",
        ["SKY-PN-ST-CRE-HC"] = "叠叠蟹徽章",
        ["SKY-PN-ST-CRE-MA"] = "鲲鹏徽章",
        ["SKY-PN-ST-CRE-NT"] = "自然海龟徽章",
        ["SKY-PN-ST-EXP-BH"] = "梦想熊抱徽章",
        ["SKY-PN-ST-EXP-DB"] = "二重奏鞠躬徽章",
        ["SKY-PN-ST-EXP-EPL"] = "魔法打闹徽章(魔法帽款)",
        ["SKY-PN-ST-EXP-EPR"] = "魔法打闹徽章(粗辫款)",
        ["SKY-PN-ST-EXP-SH"] = "追忆拾光钥匙扣",
        ["SKY-PN-ST-HOL-ED"] = "绿芽斗篷徽章",
        ["SKY-PN-ST-HOL-EDF"] = "地球日友谊徽章",
        ["SKY-PN-ST-HOL-SISL"] = "知己徽章(雨伞款)",
        ["SKY-PN-ST-HOL-SISR"] = "知己徽章(篝火款)",
        ["SKY-PN-ST-HOL-SP"] = "秋千徽章-特别款 Ⅰ",
        ["SKY-PN-ST-MAS-CB"] = "矮人面具徽章",
        ["SKY-PN-ST-MAS-FT"] = "福虎面具徽章",
        ["SKY-PN-ST-MAS-GF"] = "感恩狐狸面具徽章",
        ["SKY-PN-ST-MAS-NY"] = "福娃面具徽章",
        ["SKY-PN-ST-MAS-RA"] = "音韵演员面具徽章",
        ["SKY-PN-ST-MI-HH"] = "和谐竖琴徽章",
        ["SKY-PN-ST-MI-RP"] = "音韵钢琴徽章",
        ["SKY-PN-ST-MI-SH"] = "哨兵号角徽章",
        ["SKY-PN-ST-PL-HC"] = "叠叠蟹毛绒钥匙扣",
        ["SKY-PN-ST-POR-CP"] = "预言山谷徽章",
        ["SKY-PN-ST-POR-FA"] = "遗忘方舟徽章",
        ["SKY-PN-ST-POR-HF"] = "雨林秘境徽章",
        ["SKY-PN-ST-POR-HV"] = "隐士山谷徽章",
        ["SKY-PN-ST-POR-SD"] = "星光沙漠徽章",
        ["SKY-PN-ST-POR-SI"] = "圣域群岛徽章",
        ["SKY-PN-ST-PRO-BC"] = "生日蛋糕徽章",
        ["SKY-PN-ST-PRO-BT"] = "花憩茶桌徽章",
        ["SKY-PN-ST-PRO-CA"] = "大炮徽章",
        ["SKY-PN-ST-PRO-LB"] = "爱之船徽章",
        ["SKY-PN-ST-PRO-LS"] = "爱之跷跷板徽章",
        ["SKY-PN-ST-PRO-LT"] = "灯笼徽章",
        ["SKY-PN-ST-SPL-RS"] = "彩虹魔法徽章",
        ["SKY-PN-ST-SUM-CC"] = "公主抱徽章",
        ["SKY-PN-ST-SUM-DF"] = "冥龙烟花徽章",
        ["SKY-PN-ST-SUM-FF"] = "幸运烟花徽章",
        ["SKY-PN-ST-SUM-FW"] = "幸运烟花徽章",
        ["SKY-PN-ST-SUM-HM"] = "昼夜徽章",
        ["SKY-PN-ST-SUM-HM2"] = "昼夜徽章",
        ["SKY-PN-ST-SUM-NF"] = "新年烟花徽章",
        ["SKY-PN-ST-SUM-PPB"] = "马蹄莲花憩徽章",
        ["SKY-PN-ST-SUM-SF"] = "向日葵花憩徽章",
        ["SKY-PN-ST-SUM-SP"] = "云野传说徽章",
        ["SKY-PN-ST-SUM-WB"] = "紫藤花憩徽章",
        ["SKY-PN-ST-TGC-LO"] = "TGC徽章",
        ["SKY-ST-BG-FS-EC"] = "Sky发型纽扣徽章 — 魔法木匠",
        ["SKY-ST-BG-FS-EH"] = "Sky发型纽扣徽章 — 魔法草药师",
        ["SKY-ST-BG-FS-SG"] = "Sky发型纽扣徽章 — 圣岛登山者",
        ["SKY-ST-BG-FS-VS"] = "Sky发型纽扣徽章 — 霞谷观众",
        ["SKY-ST-BG-FS-VTL"] = "Sky发型纽扣徽章 — 霞谷先祖 - 左",
        ["SKY-ST-BG-FS-VTR"] = "Sky发型纽扣徽章 — 霞谷先祖 - 右",
        ["SKY-ST-BP-ANC-EOF"] = "光遇马口铁徽章 - 雨林先祖",
        ["SKY-ST-BP-ANC-GW"] = "先祖纽扣徽章 — 暮土先祖",
        ["SKY-ST-BP-ANC-HF"] = "先祖纽扣徽章 — 雨林先祖",
        ["SKY-ST-BP-ANC-TB"] = "光遇马口铁徽章 - 内秀书虫",
        ["SKY-ST-BP-ANC-VK"] = "先祖纽扣徽章 — 禁阁先祖",
        ["SKY-ST-BP-ANC-VT"] = "先祖纽扣徽章 — 霞谷先祖",
        ["SKY-ST-BP-BD-24Q3"] = "Sky纽扣徽章 — 兔子舞",
        ["SKY-ST-BP-BK-PPB"] = "《光·遇》立体绘本光栅马口铁",
        ["SKY-ST-BP-BS-24Q3"] = "Sky纽扣徽章 — 蝴蝶",
        ["SKY-ST-BP-COB-AU1"] = "Sky x AURORA 纽扣徽章 I",
        ["SKY-ST-BP-COB-LPPI"] = "Sky x Le Petit Prince 纽扣徽章 I",
        ["SKY-ST-BP-COS-DM"] = "光遇马口铁徽章 - 恶作剧之日",
        ["SKY-ST-BP-COS-MF"] = "光遇马口铁徽章 - 恶作剧猫耳",
        ["SKY-ST-BP-CRE-CR"] = "光遇植绒马口铁徽章 — 螃蟹",
        ["SKY-ST-BP-CRE-DD"] = "光遇饼干马口铁徽章 - 冥龙",
        ["SKY-ST-BP-CRE-FLO"] = "光遇植绒马口铁徽章 — 小奥",
        ["SKY-ST-BP-CRE-JF"] = "光遇饼干马口铁徽章 - 水母",
        ["SKY-ST-BP-CRE-LO"] = "Sky饼干纽扣徽章 - 小奥",
        ["SKY-ST-BP-CRE-MA"] = "光遇植绒马口铁徽章 — 鲲鹏",
        ["SKY-ST-BP-FS-SG"] = "Sky纽扣徽章 - 贴贴",
        ["SKY-ST-BP-HOL-AL"] = "光遇马口铁徽章 - 马蹄莲",
        ["SKY-ST-BP-HOL-AP"] = "光遇马口铁徽章 — 杏花",
        ["SKY-ST-BP-HOL-CB"] = "光遇马口铁徽章 - 樱花",
        ["SKY-ST-BP-HOL-EL"] = "光遇马口铁徽章 - 光影相拥",
        ["SKY-ST-BP-HOL-LR"] = "光遇马口铁徽章 - 波光共影",
        ["SKY-ST-BP-HOL-ME"] = "光遇马口铁徽章 — 信使",
        ["SKY-ST-BP-HOL-ML"] = "光遇马口铁徽章 - 仲夏闲凉",
        ["SKY-ST-BP-HOL-OI"] = "光遇马口铁徽章 - 时光笔触",
        ["SKY-ST-BP-HOL-SF"] = "光遇马口铁徽章 — 向日葵",
        ["SKY-ST-BP-HOL-WC"] = "光遇马口铁徽章 - 温暖同行",
        ["SKY-ST-BP-HOL-WI"] = "光遇马口铁徽章 - 紫藤花",
        ["SKY-ST-BP-KD-WI1MD"] = "光之子纽扣徽章 — 冬季I - 中号",
        ["SKY-ST-BP-KD-WI2MD"] = "光之子纽扣徽章 — 冬季II - 中号",
        ["SKY-ST-BP-KD-WI3SM"] = "光之子纽扣徽章 — 冬季III - 小号",
        ["SKY-ST-BP-KD-WI4SM"] = "光之子纽扣徽章 — 冬季IV - 小号",
        ["SKY-ST-BP-KD-WI5LG"] = "光之子纽扣徽章 — 冬季V - 大号",
        ["SKY-ST-BP-KD-WI6LG"] = "光之子纽扣徽章 — 冬季VI - 大号",
        ["SKY-ST-BP-KD-WI7LG"] = "光之子纽扣徽章 — 冬季VII - 大号",
        ["SKY-ST-BP-KD-WI8MD"] = "光之子纽扣徽章 — 冬季VIII - 中号",
        ["SKY-ST-BP-LEN-BO"] = "Sky光栅纽扣徽章 — 鞠躬",
        ["SKY-ST-BP-LEN-NT"] = "Sky光栅纽扣徽章 — 小憩时间",
        ["SKY-ST-BP-LEN-SG"] = "Sky光栅纽扣徽章 — 圣岛登山者",
        ["SKY-ST-BP-NP-BU"] = "Sky小憩纽扣徽章 — 兔子",
        ["SKY-ST-BP-NP-DD"] = "Sky小憩纽扣徽章 — 冥龙",
        ["SKY-ST-BP-NP-JF"] = "Sky小憩纽扣徽章 — 水母",
        ["SKY-ST-BP-O24-MW"] = "Sky纽扣徽章 — 魔法巫师",
        ["SKY-ST-BP-O24-RD"] = "Sky纽扣徽章 — 音韵导演",
        ["SKY-ST-BP-RAB-BU"] = "光遇植绒马口铁徽章 — 兔子",
        ["SKY-ST-BP-RB-BU"] = "光遇饼干马口铁徽章 - 兔子",
        ["SKY-ST-BP-RG-24Q3"] = "Sky纽扣徽章 — 彩虹尾迹",
        ["SKY-ST-BP-TT-DP"] = "运动会纽扣徽章 — 云野先祖",
        ["SKY-ST-BP-TT-GW"] = "运动会纽扣徽章 — 暮土先祖",
        ["SKY-ST-BP-TT-HF"] = "运动会纽扣徽章 — 雨林先祖",
        ["SKY-ST-BP-TT-VT"] = "运动会纽扣徽章 — 霞谷先祖",
        ["SKY-ST-BP-WF-DF"] = "光遇马口铁徽章 - 冬季宴会",
        ["SKY-UM-ST-PRO-LU"] = "追光者雨伞",
        ["SKY-UM-ST-PRO-LU-2022"] = "追光者雨伞",
    };

    public static string? TryRecognize(string? url) => TryName(TrySku(url));

    public static string? TryName(string? sku)
    {
        if (string.IsNullOrWhiteSpace(sku)) return null;
        return Names.TryGetValue(sku, out var name) ? name : null;
    }

    public static string? TrySku(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return null;
        var match = SkuParam.Match(url);
        if (!match.Success) return null;
        var payload = Uri.UnescapeDataString(match.Groups[1].Value);
        var text = DecodeText(payload);
        if (string.IsNullOrEmpty(text)) return null;
        string? best = null;
        foreach (var sku in Names.Keys)
        {
            if (text.Contains(sku, StringComparison.OrdinalIgnoreCase)
                && (best is null || sku.Length > best.Length))
                best = sku;
        }
        return best;
    }

    private static readonly System.Text.RegularExpressions.Regex SkuParam = new(
        @"[?&]s=([^&#]+)",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

    private static string? DecodeText(string raw)
    {
        var bytes = Decode64(raw);
        if (bytes is null || bytes.Length == 0) return null;
        var text = System.Text.Encoding.Latin1.GetString(bytes);
        var nested = Decode64(text.Trim());
        if (nested is { Length: > 0 })
        {
            var inner = System.Text.Encoding.Latin1.GetString(nested);
            if (inner.Contains("SKY-", StringComparison.OrdinalIgnoreCase))
                return inner;
        }
        return text;
    }

    private static byte[]? Decode64(string raw)
    {
        var s = raw.Trim().Replace('-', '+').Replace('_', '/');
        var pad = s.Length % 4;
        if (pad == 1) return null;
        if (pad > 0) s = s.PadRight(s.Length + (4 - pad), '=');
        try
        {
            return Convert.FromBase64String(s);
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
