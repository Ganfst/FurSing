using System.Security.Cryptography;
using FurSing.Core.Model;
using SkiaSharp;
using static FurSing.Rendering.Tests.RenderingTestKit;

namespace FurSing.Rendering.Tests;

/// <summary>
/// Fija los píxeles de un proyecto que no usa las opciones de texto ni la tarjeta de título de M10, tal como se
/// dibujaban antes de añadirlas. Con Segoe UI en negrita; en una máquina sin esa fuente no se comparan.
/// </summary>
public class DefaultLookPinsTests
{
    private static readonly (string Style, int TimeMs, string Hash)[] Golden =
    [
        ("default", 0, "D3F033A21D0B5CF6C838C1E8E94DFE1C42CC5B7180C422335AB1BA6F1933941C"),
        ("default", 9000, "5E9D8B49A3776F0DD760850F048C088405A3896C0025CEFA150882F4D0758DE7"),
        ("default", 10200, "D06FE2CC19AF92FE887A29CAFA1230E9FE64C8AF9BD468CDD4A07025C7E4707B"),
        ("default", 11000, "41C1B3A4AF9D6129A2460025B0B32D60C7D6A04C7D8ABA6EE35ED2CBAF5997EF"),
        ("default", 12250, "A2E4E2CB524CCCE41181DE43CD101B5A8B8B552921710E0EED6DD2701E9B5FA4"),
        ("default", 13000, "E7AF5FDFABA8203ED20516725B71373BD3A96795AB051E0F1AC7217E719F460F"),
        ("default", 13900, "CEF38820CDC114BF9808CBC92DB2B2986BD5EAA4E39731E1F7F622644C3A2234"),
        ("default", 21000, "61E74FAF61E16162701BB119911DEF9CAE0FEF35AE857ED715FE42F101DBD51F"),
        ("default", 22500, "D1CFB3D0927DE3B90F5B09181CB4D10F67EB20EA29E501C2636F1861824DDBFE"),
        ("left1", 0, "D3F033A21D0B5CF6C838C1E8E94DFE1C42CC5B7180C422335AB1BA6F1933941C"),
        ("left1", 9000, "F37340BE33B7B4F154D824877F7BB63077CD8D5B65EC63869A9FF97C91CE5A46"),
        ("left1", 10200, "FD36C4FA5AFDE07C6BF1DC0DE0E701508A3506450A1B40961385B4B3B38C4E38"),
        ("left1", 11000, "35171E646EBC1961134EA5EEF16A995D5F5C821C7AC448CD9278A83DD7B3DCB0"),
        ("left1", 12250, "77D99408A15EF9B319C533315BC3789D1BE3ED05251D77CFDE285370E0A966E0"),
        ("left1", 13000, "4DA2D015111B2B427C33AE5B427F8414831D48F56CA8510442325F2375E5BF03"),
        ("left1", 13900, "FA8691AC082FE1554760F862B5EBD5F9FC54E41887E9DED9E17CA821A77997C9"),
        ("left1", 21000, "78E5F03CC58871781015831F7944B29254005320216F29BBDBF14C446AE5AD1E"),
        ("left1", 22500, "7CCE36F96555DAB989C6B36E1E5A56B828A5269B5CEF41CF01FFDF663D5AD0CA"),
        ("right3", 0, "D3F033A21D0B5CF6C838C1E8E94DFE1C42CC5B7180C422335AB1BA6F1933941C"),
        ("right3", 9000, "2E5E27EC14E1A81E7EA0A86F16B6ABAAAD615FBA39A2770FE9BABBD17CD7F3BB"),
        ("right3", 10200, "82F4E77C052800996D40722AA9B4D23E58107A0A78A9B5BDDBB96CB4FC5034D5"),
        ("right3", 11000, "9B646815D1788DE44126C24FC23B83544528AEA458DB44BAA0CE720ABDAAE93D"),
        ("right3", 12250, "F76E84F7ADA4DFC4F5B18681A0D6F31A51191CCF3DA2718EF6FD8218604D593D"),
        ("right3", 13000, "98ECBD68DB7E70DC6CDEAAD004C7CD2F51E7A4D62A7E28F844C847AC275D2B7D"),
        ("right3", 13900, "9842E14ACF43725E4BBFD5CF57467CA2E5428B798DA229BA656C7AC68B89F5F4"),
        ("right3", 21000, "73E0F7C9AD835E1978CFB284E312E114BC238540B62B58C2DA975D6CEA83BE1F"),
        ("right3", 22500, "45A2ABE5ED9986AB3E338F710B25AB363919EA1A6AC09F889E4F472D0C540925"),
        ("big4", 0, "D3F033A21D0B5CF6C838C1E8E94DFE1C42CC5B7180C422335AB1BA6F1933941C"),
        ("big4", 9000, "DC43D746B70B560CD2549CF7900F5B7844874621CB309C3E754C0B19A6EB423E"),
        ("big4", 10200, "AF1987A954CF820E58F434693F884B6D241C08011A167169291C7C2B0B33E1F8"),
        ("big4", 11000, "35C3B9FA6F3516C61C6A97B1C4EB7587C452B8638865DC1BCF66942D99A77D23"),
        ("big4", 12250, "64009E5479C332B9FF70862F36FBB2A8D7CFB1CA227EA6E3FB70DD994BB862E0"),
        ("big4", 13000, "F0DF3494A6F205C90DD61824ACD58C0E79CB88F1F85796143795D024D04F9E53"),
        ("big4", 13900, "F9AB0B3789E9DFCF86807F1A3427E228520A8E675F0F28F27AF25BF53A43B9EE"),
        ("big4", 21000, "BB1DA896EE42EBD3C93B45599BB3FC4B7A601BC47C2A9AD1D5674727C98F1A43"),
        ("big4", 22500, "BC5D1409C8E07F1CAC51C62BFB4990D80DADA589D53BE69E9957C274BB739092"),
        ("colors", 0, "D3F033A21D0B5CF6C838C1E8E94DFE1C42CC5B7180C422335AB1BA6F1933941C"),
        ("colors", 9000, "ABAD128D37E146D39C8D90911EB72A6DE26177844A75F826E817E88BB10168BC"),
        ("colors", 10200, "CC12F804CDB0B5E5E7B309174B299D0A9928432A02B159A67647C0BD44A27D4C"),
        ("colors", 11000, "3FF2F99951C228152952D3C8AF2DCFD3694973CF41E3D0D93C6025F18569DFE5"),
        ("colors", 12250, "EBAAABF23564FBAB461C2C19404143D61657CD2D9CB1791CC9B4AEF992244C95"),
        ("colors", 13000, "C90E3B4F0CE9A9BEA600B9DC90F040E9C44800F5A6DF2E4AF41CA6172EF895E8"),
        ("colors", 13900, "EE870ECA22BC426D0D3C64B1F1513C3DCD75FB595656E82480C8FB7210E309A4"),
        ("colors", 21000, "10F96601CFC0E89671D34884B518508AC05FBB9A4AC1B911D2944815CB23C553"),
        ("colors", 22500, "202E97EF2B6D9E82EA7315C2F3077F54373B9B909F95764E92F9572732F936C2"),
    ];

    private static KaraokeStyle StyleOf(string name) => name switch
    {
        "default" => Plain(new KaraokeStyle { FontFamily = "Segoe UI" }),
        "left1" => Plain(new KaraokeStyle { FontFamily = "Segoe UI", Alignment = LyricsAlignment.Left, LinesToDisplay = 1 }),
        "right3" => Plain(new KaraokeStyle { FontFamily = "Segoe UI", Alignment = LyricsAlignment.Right, LinesToDisplay = 3 }),
        "big4" => Plain(new KaraokeStyle { FontFamily = "Segoe UI", FontSize = 160, LinesToDisplay = 4, LineSpacing = 2 }),
        _ => Plain(new KaraokeStyle
        {
            FontFamily = "Segoe UI",
            TextColor = new RgbColor(10, 200, 30),
            HighlightColor = new RgbColor(250, 250, 0),
            FontSize = 90,
        }),
    };

    // Los estilos nuevos traen transiciones de página; estas pruebas fijan los píxeles de la letra sin ellas.
    private static KaraokeStyle Plain(KaraokeStyle style)
    {
        style.PageIn = PageTransition.None;
        style.PageOut = PageTransition.None;
        return style;
    }

    private static bool HasSegoeUi()
    {
        using var typeface = SKTypeface.FromFamilyName("Segoe UI", SKFontStyle.Bold);
        return typeface is not null && string.Equals(typeface.FamilyName, "Segoe UI", StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Frames_without_the_new_options_keep_their_pixels()
    {
        if (!HasSegoeUi())
            return;

        foreach (var (name, timeMs, hash) in Golden)
        {
            using var bitmap = RenderFrame(640, 360, SongE1(), StyleOf(name), timeMs);
            Assert.True(
                hash == Convert.ToHexString(SHA256.HashData(bitmap.Bytes)),
                $"El cuadro {name} en {timeMs} ms cambió.");
        }
    }

    [Fact]
    public void Project_overload_with_the_title_card_off_draws_the_same_frames()
    {
        if (!HasSegoeUi())
            return;

        foreach (var (name, timeMs, hash) in Golden)
        {
            var project = new KaraokeProject { Lines = SongE1(), Style = StyleOf(name) };
            project.TitleCard.Enabled = false;
            using var bitmap = RenderProject(640, 360, project, timeMs);
            Assert.True(
                hash == Convert.ToHexString(SHA256.HashData(bitmap.Bytes)),
                $"El cuadro {name} en {timeMs} ms cambió con el proyecto.");
        }
    }
}
