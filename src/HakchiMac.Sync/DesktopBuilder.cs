using System.Text;

namespace HakchiMac.Sync;

/// <summary>Genera los archivos .desktop que entiende el menú de la consola (clover).</summary>
public static class DesktopBuilder
{
    public const string NesApplication = "/bin/clover-kachikachi-wr";
    public const string NesDefaultArgs =
        "--guest-overscan-dimensions 0,0,9,3 --initial-fadein-durations 3,2 --volume 75 --enable-armet";
    public const string FdsDefaultArgs =
        "--guest-overscan-dimensions 0,0,9,3 --initial-fadein-durations 10,2 --volume 75 --enable-armet --fds-auto-disk-side-switch-on-keypress";
    public const string SnesApplication = "/bin/clover-canoe-shvc-wr -rom";
    public const string SnesDefaultArgs = "--volume 100 -rollback-snapshot-period 600";

    public const string FolderExec = "/bin/chmenu";
    public const string GamesPath = "/var/games";
    public const string SavesPath = "/var/saves";

    public static string NesGame(string code, string title, int saveCount = 0) =>
        Game(code, title, $"{NesApplication} {GamesPath}/{code}/{code}.nes {NesDefaultArgs}", saveCount);

    public static string FdsGame(string code, string title) =>
        Game(code, title, $"{NesApplication} {GamesPath}/{code}/{code}.fds {FdsDefaultArgs}", 0);

    public static string SnesGame(string code, string title, int saveCount = 0) =>
        Game(code, title, $"{SnesApplication} {GamesPath}/{code}/{code}.sfrom {SnesDefaultArgs}", saveCount);

    private static string Game(string code, string title, string exec, int saveCount)
    {
        title = RegexSafeTitle(title);
        var sort = title.ToLowerInvariant();
        return $"""
            [Desktop Entry]
            Type=Application
            Exec={exec}
            Path={SavesPath}/{code}
            Name={title}
            CePrefix=
            Icon={GamesPath}/{code}/{code}.png

            [X-CLOVER Game]
            Code={code}
            TestID=0
            ID=0
            Players=1
            Simultaneous=0
            ReleaseDate=
            SaveCount={saveCount}
            SortRawTitle={sort}
            SortRawPublisher=
            Copyright=

            [m2engage]
            regionTag=
            sortRawGenre=
            index=
            demo_time=
            country=

            [Description]
            Text = 
            """;
    }

    /// <summary>
    /// .desktop de una carpeta o del botón "volver". Réplica de NesMenuFolder de
    /// hakchi2 CE: Exec=/bin/chmenu {childIndex:D3} /var/games y TestID=777.
    /// </summary>
    public static string Folder(string code, int childMenuIndex, string name, bool back)
    {
        name = RegexSafeTitle(name);
        var sortPrefix = back ? "я" : "э";
        var sort = sortPrefix + name.ToLowerInvariant();
        return $"""
            [Desktop Entry]
            Type=Application
            Exec={FolderExec} {childMenuIndex:D3} {GamesPath}
            Path={SavesPath}/FOLDER
            Name={name}
            CePrefix=
            Icon={GamesPath}/{code}/{code}.png

            [X-CLOVER Game]
            Code={code}
            TestID=777
            ID=0
            Players=2
            Simultaneous=1
            ReleaseDate=0000-00-00
            SaveCount=0
            SortRawTitle={sort}
            SortRawPublisher=!!!!!!!!!!
            Copyright=

            [m2engage]
            regionTag=
            sortRawGenre=
            index=
            demo_time=
            country=

            [Description]
            Text = 
            """;
    }

    private static string RegexSafeTitle(string title) =>
        System.Text.RegularExpressions.Regex.Replace(title, @"'(\d)", "`$1");

    public static byte[] Utf8NoBom(string text) => new UTF8Encoding(false).GetBytes(text);
}
