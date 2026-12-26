// GameHelpContent.cs
// 主菜单与暂停共用的玩法说明：每页只讲一个操作
public static class GameHelpContent
{
    public struct Page
    {
        public string icon;
        public string text;
    }

    public static readonly Page[] Pages =
    {
        new Page { icon = "clock", text = "每天大约 2 分钟。时间走完，岛就翻过一页。" },
        new Page { icon = "build", text = "点右下角的建造按钮，选一栋建筑，在地图上点一下选位置，再点确认。" },
        new Page { icon = "cat_road", text = "选「道路」卡片，点地图选起点，按住拖动可一次铺一段；点下方确认铺路，点取消结束连续铺路。路要接到喷泉才算通。" },
        new Page { icon = "cat_home", text = "住宅会自动收租金。接上喷泉路网才会营业，人口越多商店卖得越快。" },
        new Page { icon = "cat_production", text = "农田自动产货，商店自动把货卖成现金。库存满了就多开几家商店。" },
        new Page { icon = "cat_road", text = "商店只服务道路 20 格内的住宅，距离越远客流越少；住宅离商店太远会显示“距离过远”。" },
        new Page { icon = "build", text = "三栋相关的建筑凑在一起会形成组合（如甜蜜街角、乡村集市），点开建筑详情可看已成型和还差什么的组合。" },
        new Page { icon = "cat_home", text = "搬迁每天第一次免费，之后再搬收 5% 造价；拆除只返还 70%，道路全额返还。" },
        new Page { icon = "kira", text = "拿不准的时候，点左下角的琪拉，看看她的建议。" },
    };
}
