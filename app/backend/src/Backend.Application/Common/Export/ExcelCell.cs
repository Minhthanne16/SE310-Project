using System.Globalization;
using System.IO.Compression;
using System.Security;
using System.Text;

namespace Backend.Application.Common.Export;

// Ô văn bản an toàn cho tệp xuất (PDR-048/078/079): chuỗi bắt đầu bằng = + - @ (kể cả sau
// khoảng trắng, tab, xuống dòng) thêm ' phía trước để Excel không hiểu là công thức.
public static class ExcelCell
{
    public static string Safe(string? value)
    {
        var text = value ?? string.Empty;
        var trimmed = text.TrimStart(' ', '\t', '\r', '\n');
        return trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@' ? "'" + text : text;
    }
}

// Một sheet: tên và các dòng (dòng đầu là tiêu đề).
public sealed record XlsxSheet(string Name, IReadOnlyList<IReadOnlyList<string>> Rows);

// Ghi tệp .xlsx tối thiểu (SpreadsheetML) bằng System.IO.Compression, không cần thư viện ngoài.
// Mọi ô ghi kiểu chuỗi (inlineStr) đã qua ExcelCell.Safe: số điểm giữ dạng "7.13" như DESIGN/02.
public static class XlsxWriter
{
    private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    public static void Write(Stream output, IReadOnlyList<XlsxSheet> sheets)
    {
        if (sheets.Count == 0) throw new ArgumentException("Cần ít nhất một sheet.", nameof(sheets));
        using var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        Entry(zip, "[Content_Types].xml", ContentTypes(sheets.Count));
        Entry(zip, "_rels/.rels",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
            "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
            "</Relationships>");
        var workbook = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            .Append($"<workbook xmlns=\"{MainNs}\" xmlns:r=\"{RelNs}\"><sheets>");
        var rels = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            .Append("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        for (var i = 0; i < sheets.Count; i++)
        {
            var n = i + 1;
            workbook.Append($"<sheet name=\"{Xml(SheetName(sheets[i].Name))}\" sheetId=\"{n}\" r:id=\"rId{n}\"/>");
            rels.Append($"<Relationship Id=\"rId{n}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet{n}.xml\"/>");
            Entry(zip, $"xl/worksheets/sheet{n}.xml", Sheet(sheets[i].Rows));
        }
        var styles = sheets.Count + 1;
        rels.Append($"<Relationship Id=\"rId{styles}\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles\" Target=\"styles.xml\"/>");
        Entry(zip, "xl/workbook.xml", workbook.Append("</sheets></workbook>").ToString());
        Entry(zip, "xl/_rels/workbook.xml.rels", rels.Append("</Relationships>").ToString());
        // Kiểu 0 mặc định, kiểu 1 in đậm cho dòng tiêu đề.
        Entry(zip, "xl/styles.xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
            $"<styleSheet xmlns=\"{MainNs}\">" +
            "<fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts>" +
            "<fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills>" +
            "<borders count=\"1\"><border><left/><right/><top/><bottom/><diagonal/></border></borders>" +
            "<cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs>" +
            "<cellXfs count=\"2\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/>" +
            "<xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/></cellXfs>" +
            "</styleSheet>");
    }

    private static string ContentTypes(int sheetCount)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            .Append("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">")
            .Append("<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>")
            .Append("<Default Extension=\"xml\" ContentType=\"application/xml\"/>")
            .Append("<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>")
            .Append("<Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
        for (var n = 1; n <= sheetCount; n++)
            sb.Append($"<Override PartName=\"/xl/worksheets/sheet{n}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
        return sb.Append("</Types>").ToString();
    }

    private static string Sheet(IReadOnlyList<IReadOnlyList<string>> rows)
    {
        var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
            .Append($"<worksheet xmlns=\"{MainNs}\"><sheetData>");
        for (var r = 0; r < rows.Count; r++)
        {
            sb.Append($"<row r=\"{r + 1}\">");
            for (var c = 0; c < rows[r].Count; c++)
            {
                var style = r == 0 ? " s=\"1\"" : string.Empty;
                sb.Append($"<c r=\"{Column(c)}{r + 1}\" t=\"inlineStr\"{style}><is><t xml:space=\"preserve\">")
                    .Append(Xml(ExcelCell.Safe(rows[r][c])))
                    .Append("</t></is></c>");
            }
            sb.Append("</row>");
        }
        return sb.Append("</sheetData></worksheet>").ToString();
    }

    // 0 → A, 25 → Z, 26 → AA.
    public static string Column(int index)
    {
        var name = string.Empty;
        for (var n = index + 1; n > 0; n = (n - 1) / 26)
            name = (char)('A' + (n - 1) % 26) + name;
        return name;
    }

    // Tên sheet: tối đa 31 ký tự, không chứa : \ / ? * [ ].
    private static string SheetName(string name)
    {
        var clean = new string(name.Where(ch => ch is not (':' or '\\' or '/' or '?' or '*' or '[' or ']')).ToArray());
        return clean.Length > 31 ? clean[..31] : clean;
    }

    // Bỏ ký tự điều khiển XML 1.0 không cho phép rồi escape.
    private static string Xml(string text)
    {
        var allowed = new string(text.Where(ch => ch is '\t' or '\n' or '\r' || ch >= ' ').ToArray());
        return SecurityElement.Escape(allowed) ?? string.Empty;
    }

    private static void Entry(ZipArchive zip, string path, string content)
    {
        using var stream = zip.CreateEntry(path, CompressionLevel.Optimal).Open();
        var bytes = new UTF8Encoding(false).GetBytes(content);
        stream.Write(bytes, 0, bytes.Length);
    }
}

// Tên tệp an toàn (khớp slugify ở frontend lib/xlsx.ts): bỏ dấu, chữ thường, ký tự lạ thành "-".
public static class ExportNames
{
    public static string Slug(string text)
    {
        var plain = text.Replace('đ', 'd').Replace('Đ', 'D').Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in plain)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            var c = char.ToLowerInvariant(ch);
            sb.Append(c is >= 'a' and <= 'z' or >= '0' and <= '9' ? c : '-');
        }
        var slug = string.Join('-', sb.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        return slug.Length == 0 ? "dot" : slug;
    }

    // Tên một phần trong zip: chỉ giữ tên tệp (bỏ đường dẫn, "..", ký tự điều khiển), cắt độ dài,
    // đệm số khi trùng trong cùng thư mục (chống zip slip).
    public static string SafeFileName(string? name, ISet<string> taken, string fallback = "tep.pdf")
    {
        var baseName = Path.GetFileName((name ?? string.Empty).Replace('\\', '/').Split('/').Last());
        var clean = new string(baseName.Where(ch => !char.IsControl(ch) && ch is not (':' or '*' or '?' or '"' or '<' or '>' or '|')).ToArray()).Trim(' ', '.');
        if (clean.Length == 0) clean = fallback;
        var ext = Path.GetExtension(clean);
        var stem = Path.GetFileNameWithoutExtension(clean);
        if (stem.Length > 100) stem = stem[..100];
        var candidate = stem + ext;
        for (var i = 2; !taken.Add(candidate.ToLowerInvariant()); i++) candidate = $"{stem} ({i}){ext}";
        return candidate;
    }
}
