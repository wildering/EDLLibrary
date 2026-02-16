using System;
using System.Collections.Generic;
using System.Text;

namespace Loader.code.Utility
{
    public class Config
    {
        private static readonly Dictionary<ushort, string> _oemid = new()
        {
            [0x0000] = "Qualcomm",
            [0x0001] = "Foxconn/Sony",
            [0x0004] = "ZTE",
            [0x0011] = "Smartisan",
            [0x0015] = "Huawei",
            [0x0017] = "Lenovo",
            [0x0020] = "Samsung",
            [0x0029] = "Asus",
            [0x0030] = "Haier",
            [0x0031] = "LG",
            [0x0035] = "Foxconn/Nokia",
            [0x0042] = "Alcatel",
            [0x0045] = "Nokia",
            [0x0048] = "YuLong",
            [0x0051] = "Oppo/Oneplus",
            [0x0072] = "Xiaomi",
            [0x0073] = "Vivo",
            [0x0130] = "GlocalMe",
            [0x0139] = "Lyf",
            [0x0168] = "Motorola",
            [0x01B0] = "Motorola",
            [0x0208] = "Motorola",
            [0x0228] = "Motorola",
            [0x2A96] = "Micromax",
            [0x02E8] = "Lenovo",
            [0x0328] = "Motorola",
            [0x0368] = "Motorola",
            [0x03C8] = "Motorola",
            [0x00C8] = "Motorola",
            [0x0348] = "Motorola",
            [0x1043] = "Asus",
            [0x1111] = "Asus",
            [0x143A] = "Asus",
            [0x1978] = "Blackphone",
            [0x2A70] = "Oxygen"
        };

        /// <summary>
        /// 根据厂商 ID 返回品牌名称
        /// </summary>
        public static string GetoemidName(string oemidhex)
        {
            if (string.IsNullOrWhiteSpace(oemidhex))
                return oemidhex;

            // 去掉可选的 0x/0X 前缀
            if (oemidhex.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
                oemidhex.StartsWith("0X", StringComparison.OrdinalIgnoreCase))
            {
                oemidhex = oemidhex.Substring(2);
            }

            // 解析十六进制
            if (ushort.TryParse(oemidhex,
                              System.Globalization.NumberStyles.HexNumber,
                              null,
                              out ushort id))
            {
                return _oemid.TryGetValue(id, out var name)
                       ? name
                       : oemidhex;
            }
            return oemidhex;
        }
        
        private static readonly Dictionary<uint, string> _msmid = new()
        {
            
            [0x9440E1] = "QDF2432",
            [0x9780E1] = "IPQ4018",
            [0x9790E1] = "IPQ4019",
            [0x0160E1] = "QCA4020",
            [0x9D00E1] = "APQ8076",
            [0x08A0E1] = "APQ807x",
            [0x9000E1] = "APQ8084",
            [0x9010E1] = "APQ8084",           // Snapdragon 805
            [0x9630E1] = "APQ8092",
            [0x9410E1] = "APQ8094",           // Snapdragon 810
            [0x0940E1] = "MSM8905",
            [0x9600E1] = "MSM8909",           // Snapdragon 210
            [0x9680E1] = "APQ8009",
            [0x0510E1] = "MSM8909w",
            [0x0520E1] = "APQ8009w",
            [0x0960E1] = "SDX24",
            [0x0970E1] = "SDX24M",
            [0x7050E1] = "MSM8916",           // Snapdragon 410
            [0x7060E1] = "APQ8016",
            [0x0560E1] = "MSM8917",           // Snapdragon 425
            [0x0860E1] = "MSM8920",
            [0x91B0E1] = "MSM8929",           // Snapdragon 415
            [0x04F0E1] = "MSM8937",
            [0x90B0E1] = "MSM8939",           // Snapdragon 615
            [0x90C0E1] = "APQ8036",
            [0x0500E1] = "APQ8037",
            [0x90D0E1] = "APQ8039",           // Snapdragon 615
            [0x9620E1] = "MSM8208",           // SDM205
            [0x06B0E1] = "MSM8940",
            [0x9720E1] = "MSM8952",           // Snapdragon 652
            [0x0460E1] = "MSM8953",           // Snapdragon 636
            [0x0660E1] = "APQ8053",           // Snapdragon 652
            [0x9900E1] = "MSM8976",           // Snapdragon 652
            [0x9690E1] = "MSM8992",           // Snapdragon 808
            [0x9400E1] = "MSM8994",           // Snapdragon 808
            [0x9470E1] = "MSM8996",           // Snapdragon 820
            [0x06F0E1] = "MSM8996AU",
            [0x0630E1] = "MSM8996AU",
            [0x05E0E1] = "MSM8998_SDM835",
            [0x94B0E1] = "MSM9055",
            [0x7F00E1] = "MDM8225",
            [0x7F30E1] = "MDM8225M",
            [0x9730E1] = "MDM9206_MDM9607tx",
            [0x9530E1] = "MDM9245M",
            [0x9200E1] = "MDM9635",           // Snapdragon X7
            [0x04A0E1] = "MDM9607",
            [0x9670E1] = "MDM9609",
            [0x8090E1] = "MDM9916",
            [0x80B0E1] = "MDM9955",
            [0x9210E1] = "MDM9x35",
            [0x9500E1] = "MDM9x40",
            [0x9540E1] = "MDM9x45",
            [0x03A0E1] = "MDM9x50",           // MDM8650
            [0x7F50E1] = "MDM9x25",           // Snapdragon X5
            [0x7F40E1] = "MDM9625",           // Snapdragon X5
            [0x7F10E1] = "MSM9225_1",         // Snapdragon X5
            [0x0320E1] = "MDM9250",           // MDM9x50, Snapdragon X16
            [0x0340E1] = "MDM9255",           // MDM9x55
            [0x0390E1] = "MDM9350",           // MDM9x50
            [0x03B0E1] = "MDM9x55",
            [0x07D0E1] = "MDM9x60",           // SDX20
            [0x07F0E1] = "MDM9x65",
            [0x1280E1] = "fsm100xx",
            [0x1650E1] = "FSM10000",
            [0x1680E1] = "FSM10005",
            [0x1690E1] = "FSM10010",
            [0x16A0E1] = "FSM10051",
            [0x16B0E1] = "FSM10056",
            [0x1530E1] = "ipq5018",
            [0x0C50E1] = "sda439",
            [0x1610E1] = "olympic_v1",        // Snapdragon 439
            [0x1720E1] = "olympic_v1_hybrid",
            [0x1060E1] = "qm215",
            [0x0BE0E1] = "SDM429",
            [0x0BF0E1] = "SDM439",
            [0x09A0E1] = "SDM450",
            [0x0AC0E1] = "SDM630",
            [0x0BA0E1] = "SDM632",
            [0x0BB0E1] = "SDA632",
            [0x08C0E1] = "SDM660",
            [0x07B0E1] = "SDX50M",
            [0x0E50E1] = "SDX55:CD90-PG591",
            [0x0CF0E1] = "SDX55M:CD90-PH809",
            [0x1250E1] = "SA515M",
            [0x0AB0E1] = "QCA6290",
            [0x0D90E1] = "QCA6390",
            [0x1310E1] = "QCA6480",
            [0x12E0E1] = "QCA6481",
            [0x12D0E1] = "QCA6491",
            [0x0D70E1] = "QCA6595",
            [0x0D30E1] = "QCN7605",
            [0x0D50E1] = "QCN7606",
            [0x0910E1] = "SDM670",
            [0x0DB0E1] = "SDM710",
            [0x0AA0E1] = "QCS605",
            [0x0ED0E1] = "SXR1120",
            [0x0EA0E1] = "SXR1130",
            [0x08E0E1] = "SDA845",
            [0x1A60E1] = "WCN7850",
            [0x1A70E1] = "WCN7851",
            [0x1260E1] = "IPQ6018",
            [0x1070E1] = "MDM9205",
            [0x1450E1] = "agatti_mdm",
            [0x14F0E1] = "agatti",
            [0x1850E1] = "agatti_mdm_iot",
            [0x1860E1] = "qcs2290",
            [0x13F0E1] = "bitra_SDM",
            [0x1410E1] = "bitra_SDA",
            [0x1590E1] = "cedros",
            [0x1360E1] = "kamorta",
            [0x1370E1] = "kamorta_P",
            [0x1730E1] = "kamorta_IoT_modem",
            [0x1740E1] = "kamorta_IoT_APQ",
            [0x1C70E1] = "kamorta_qrb",
            [0x1B80E1] = "divar",
            [0x1350E1] = "lahaina",
            [0x1520E1] = "lahaina",
            [0x19E0E1] = "lahaina",
            [0x1A40E1] = "Vordonisi",
            [0x1420E1] = "lahaina_premier",
            [0x14A0E1] = "SC8280X",
            [0x14B0E1] = "SA8295P",
            [0x14C0E1] = "SA8540P",
            [0x16F0E1] = "mannar",
            [0x16E0E1] = "mannar_P",
            [0x1470E1] = "moselle",
            [0x10A0E1] = "nicobar",
            [0x1750E1] = "nicobar_IoT_modem",
            [0x1760E1] = "nicobar_IoT_APQ",
            [0x10B0E1] = "QCN9000",
            [0x10C0E1] = "QCN9001",
            [0x1150E1] = "QCN9002",
            [0x10D0E1] = "QCN9003",
            [0x10E0E1] = "QCN9010",
            [0x10F0E1] = "QCN9011",
            [0x1110E1] = "QCN9012",
            [0x1140E1] = "QCN9013",
            [0x0E30E1] = "qcs401",
            [0x0E40E1] = "qcs403",
            [0x1040E1] = "qcs404",
            [0x0AF0E1] = "qcs405",
            [0x0EB0E1] = "qcs407",
            [0x0400E1] = "rennell_cb",
            [0x12A0E1] = "rennell",
            [0x12B0E1] = "rennell_premier",
            [0x1490E1] = "rennell_v1.1",
            [0x1630E1] = "sd7250",
            [0x11E0E1] = "SM7250",
            [0x1430E1] = "saipan",
            [0x0950E1] = "SM6150",
            [0x0EC0E1] = "SM6150p",
            [0x0F50E1] = "SM6155",
            [0x100EE0E1] = "SM6155p",
            [0x000EE0E1] = "SA6155p",
            [0x0011C0E1] = "QCS610",
            [0x1011C0E1] = "SM6150_IoT_High",
            [0x001290E1] = "SM6150_IoT_Low",
            [0x0E60E1] = "SM7150",
            [0x0A50E1] = "SM8150",
            [0x0A60E1] = "SM8150p",
            [0x0CB0E1] = "SDM855A",
            [0x0C30E1] = "SM8250:CD90-PH805-1A",
            [0x0CE0E1] = "SM8250:CD90-PH806-1A",
            [0x0B80E1] = "sc8180x",
            [0x1230E1] = "sa8189P",
            [0x1560E1] = "SM8250",
            [0x1510E1] = "SA2150p",
            [0x14D0E1] = "SDM662",
            [0x18A0E1] = "fraser",
            [0x1920E1] = "sm7325",
            [0x1930E1] = "sc7280",
            [0x1940E1] = "sc7295",
            [0x18B0E1] = "qtang2",
            [0x12C0E1] = "sc7180",
            [0x1A90E1] = "strait",
            [0x0B70E1] = "SDM850",
            [0x0E70E1] = "SM7150p",
            [0x0E80E1] = "SA8155",
            [0x0E90E1] = "SA8155p",
            [0x1440E1] = "chitwan",
            [0x6220E1] = "MSM7227A",
            [0x8040E1] = "APQ8026",
            [0x0550E1] = "APQ8017",
            [0x90F0E1] = "APQ8037",
            [0x9770E1] = "APQ8052",
            [0x9F00E1] = "APQ8056",
            [0x9120E1] = "APQ8062",
            [0x7190E1] = "APQ8064",
            [0x9300E1] = "APQ8092",
            [0x0640E1] = "APQ8096SG",
            [0x0620E1] = "APQ8098",
            [0x8110E1] = "MSM8210",
            [0x8140E1] = "MSM8212",
            [0x0590E1] = "MSM8217",
            [0x7BE0E1] = "MSM8274_AA",
            [0x8120E1] = "MSM8610",
            [0x8160E1] = "MSM8112",
            [0x8170E1] = "MSM8510",
            [0x8100E1] = "MSM8110",
            [0x8130E1] = "MSM8810",
            [0x8080E1] = "MSM8512",
            [0x8150E1] = "MSM8612",
            [0x8010E1] = "MSM8626",
            [0x8050E1] = "MSM8926",
            [0x9180E1] = "MSM8928",
            [0x9170E1] = "MSM8628",
            [0x7210E1] = "MSM8930",
            [0x72C0E1] = "MSM8960",
            [0x9B00E1] = "MSM8956",
            [0x9100E1] = "MSM8962",
            [0x7B00E1] = "MSM8974",
            [0x7BD0E1] = "MSM8674_AA",
            [0x7B30E1] = "APQ8074",
            [0x7B40E1] = "MSM8974AB",
            [0x7B80E1] = "MSM8974Pro",
            [0x7BC0E1] = "MSM8974ABv3",
            [0x6B10E1] = "MSM8974AC",
            [0x05F0E1] = "MSM8996Pro",
            [0x06C0E1] = "MSM8997",
            [0x0480E1] = "MDM9207",
            [0x0CC0E1] = "SDM636",
            [0x0930E1] = "SDA670",
            [0x08B0E1] = "SDM845",
            [0x1970E1] = "qcm6490",
            [0x1980E1] = "qcs6490",
            [0x9820E1] = "msm8976",
            [0x8060E1] = "msm8326",
            [0x9640E1] = "msm8992",
            [0x7B50E1] = "msm8674_pro",
            [0x80D0E1] = "fsm9915",
            [0x9110E1] = "msm8262",
            [0x0BC0E1] = "sda630",
            [0x0F20E1] = "sa4155p",
            [0x0EF0E1] = "sdm660",
            [0x8030E1] = "msm8126",
            [0x9130E1] = "apq8028",
            [0x0B90E1] = "sda450",
            [0x05A0E1] = "msm8617",
            [0x13D0E1] = "qcm2150",
            [0x8020E1] = "msm8526",
            [0x80A0E1] = "fsm9965",
            [0x80F0E1] = "fsm9900",
            [0x9140E1] = "msm8128",
            [0x9160E1] = "msm8528",
            [0x08F0E1] = "sdm830",
            [0x09D0E1] = "sda658",
            [0x08D0E1] = "sdm658",
            [0x9830E1] = "apq8076",
            [0x80C0E1] = "fsm9950",
            [0x80E0E1] = "fsm9910",
            [0x15A0E1] = "qrb516",
            [0x8000E1] = "msm8226",
            [0x9D70E1] = "msm8229",
            [0x90E0E1] = "msm8236",
            [0x9660E1] = "mdm9309",
            [0x04E0E1] = "apq8096au",
            [0x9570E1] = "msm8239",
            [0x1990E1] = "OlympicLE",
            [0x0DA0E1] = "sc8180xp"
        };

        /// <summary>
        /// 根据msmid返回 SoC 名称
        /// </summary>
        public static string GetmsmidName(string msmidhex)
        {
            if (string.IsNullOrWhiteSpace(msmidhex))
                return msmidhex;

            // 去掉可选的 0x/0X 前缀
            if (msmidhex.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ||
                msmidhex.StartsWith("0X", StringComparison.OrdinalIgnoreCase))
            {
                msmidhex = msmidhex.Substring(2);
            }

            // 解析十六进制
            if (uint.TryParse(msmidhex,
                              System.Globalization.NumberStyles.HexNumber,
                              null,
                              out uint id))
            {
                return _msmid.TryGetValue(id, out var name)
                       ? name
                       : msmidhex;
            }
            return msmidhex;
        }


    }
}