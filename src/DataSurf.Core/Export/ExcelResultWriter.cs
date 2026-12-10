using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using DataSurf.Abstractions;

namespace DataSurf.Core.Export;

/// <summary>
/// 把结果写成最小可用的 xlsx。不引第三方表格库，避免 AOT 裁剪和体积代价。
/// 数字、布尔、日期保留类型，其余按文本写入；首行加粗并冻结，带自动筛选。
/// </summary>
public static class ExcelResultWriter
{
    private const string SpreadsheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string OfficeRelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>把结果集序列化为最小可用的 xlsx 包字节；数字、布尔、日期保留类型，其余按文本写入。</summary>
    /// <param name="result">待导出的查询结果。</param>
    /// <returns>xlsx 文件的完整字节数组。</returns>
    public static byte[] ToBytes(QueryResult result)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            WriteEntry(archive, "[Content_Types].xml", WriteContentTypes);
            WriteEntry(archive, "_rels/.rels", WriteRootRelationships);
            WriteEntry(archive, "xl/workbook.xml", WriteWorkbook);
            WriteEntry(archive, "xl/_rels/workbook.xml.rels", WriteWorkbookRelationships);
            WriteEntry(archive, "xl/styles.xml", WriteStyles);
            WriteEntry(archive, "xl/worksheets/sheet1.xml", writer => WriteSheet(writer, result));
        }

        return buffer.ToArray();
    }

    private static void WriteEntry(ZipArchive archive, string path, Action<XmlWriter> write)
    {
        var entry = archive.CreateEntry(path, CompressionLevel.Fastest);
        using var stream = entry.Open();
        using var writer = XmlWriter.Create(stream, new XmlWriterSettings
        {
            Encoding = new UTF8Encoding(false),
            Indent = false,
            CloseOutput = false,
        });
        write(writer);
    }

    private static void WriteContentTypes(XmlWriter writer)
    {
        writer.WriteStartDocument();
        writer.WriteStartElement("Types", "http://schemas.openxmlformats.org/package/2006/content-types");
        WriteDefault(writer, "rels", "application/vnd.openxmlformats-package.relationships+xml");
        WriteDefault(writer, "xml", "application/xml");
        writer.WriteStartElement("Override");
        writer.WriteAttributeString("PartName", "/xl/workbook.xml");
        writer.WriteAttributeString("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml");
        writer.WriteEndElement();
        writer.WriteStartElement("Override");
        writer.WriteAttributeString("PartName", "/xl/worksheets/sheet1.xml");
        writer.WriteAttributeString("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml");
        writer.WriteEndElement();
        writer.WriteStartElement("Override");
        writer.WriteAttributeString("PartName", "/xl/styles.xml");
        writer.WriteAttributeString("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static void WriteDefault(XmlWriter writer, string extension, string contentType)
    {
        writer.WriteStartElement("Default");
        writer.WriteAttributeString("Extension", extension);
        writer.WriteAttributeString("ContentType", contentType);
        writer.WriteEndElement();
    }

    private static void WriteRootRelationships(XmlWriter writer)
    {
        writer.WriteStartDocument();
        writer.WriteStartElement("Relationships", "http://schemas.openxmlformats.org/package/2006/relationships");
        WriteRelationship(writer, "rId1",
            "http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument",
            "xl/workbook.xml");
        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static void WriteWorkbook(XmlWriter writer)
    {
        writer.WriteStartDocument();
        writer.WriteStartElement("workbook", SpreadsheetNs);
        writer.WriteAttributeString("xmlns", "r", null, OfficeRelNs);
        writer.WriteStartElement("sheets");
        writer.WriteStartElement("sheet");
        writer.WriteAttributeString("name", "Result");
        writer.WriteAttributeString("sheetId", "1");
        writer.WriteAttributeString("r", "id", OfficeRelNs, "rId1");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static void WriteWorkbookRelationships(XmlWriter writer)
    {
        writer.WriteStartDocument();
        writer.WriteStartElement("Relationships", "http://schemas.openxmlformats.org/package/2006/relationships");
        WriteRelationship(writer, "rId1",
            "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet",
            "worksheets/sheet1.xml");
        WriteRelationship(writer, "rId2",
            "http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles",
            "styles.xml");
        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static void WriteRelationship(XmlWriter writer, string id, string type, string target)
    {
        writer.WriteStartElement("Relationship");
        writer.WriteAttributeString("Id", id);
        writer.WriteAttributeString("Type", type);
        writer.WriteAttributeString("Target", target);
        writer.WriteEndElement();
    }

    private static void WriteStyles(XmlWriter writer)
    {
        writer.WriteStartDocument();
        writer.WriteStartElement("styleSheet", SpreadsheetNs);
        writer.WriteStartElement("fonts");
        writer.WriteAttributeString("count", "2");
        WriteFont(writer, bold: false);
        WriteFont(writer, bold: true);
        writer.WriteEndElement();
        writer.WriteStartElement("fills");
        writer.WriteAttributeString("count", "3");
        WriteFill(writer, "none");
        WriteFill(writer, "gray125");
        writer.WriteStartElement("fill");
        writer.WriteStartElement("patternFill");
        writer.WriteAttributeString("patternType", "solid");
        writer.WriteStartElement("fgColor");
        writer.WriteAttributeString("rgb", "FFEDEFF2");
        writer.WriteEndElement();
        writer.WriteStartElement("bgColor");
        writer.WriteAttributeString("indexed", "64");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteStartElement("borders");
        writer.WriteAttributeString("count", "1");
        writer.WriteStartElement("border");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteStartElement("cellStyleXfs");
        writer.WriteAttributeString("count", "1");
        WriteXf(writer, 0, 0, 0, 0, 0, false, false);
        writer.WriteEndElement();
        writer.WriteStartElement("cellXfs");
        writer.WriteAttributeString("count", "3");
        WriteXf(writer, 0, 0, 0, 0, 0, false, false);
        WriteXf(writer, 14, 0, 0, 0, 0, true, false);
        WriteXf(writer, 0, 1, 2, 0, 0, false, true);
        writer.WriteEndElement();
        writer.WriteStartElement("cellStyles");
        writer.WriteAttributeString("count", "1");
        writer.WriteStartElement("cellStyle");
        writer.WriteAttributeString("name", "Normal");
        writer.WriteAttributeString("xfId", "0");
        writer.WriteAttributeString("builtinId", "0");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static void WriteFont(XmlWriter writer, bool bold)
    {
        writer.WriteStartElement("font");
        if (bold)
        {
            writer.WriteElementString("b", null);
        }

        writer.WriteStartElement("sz");
        writer.WriteAttributeString("val", "11");
        writer.WriteEndElement();
        writer.WriteStartElement("name");
        writer.WriteAttributeString("val", "Calibri");
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteFill(XmlWriter writer, string pattern)
    {
        writer.WriteStartElement("fill");
        writer.WriteStartElement("patternFill");
        writer.WriteAttributeString("patternType", pattern);
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static void WriteXf(
        XmlWriter writer,
        int numFmt,
        int font,
        int fill,
        int border,
        int xf,
        bool applyNumber,
        bool applyHeader)
    {
        writer.WriteStartElement("xf");
        writer.WriteAttributeString("numFmtId", numFmt.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("fontId", font.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("fillId", fill.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("borderId", border.ToString(CultureInfo.InvariantCulture));
        writer.WriteAttributeString("xfId", xf.ToString(CultureInfo.InvariantCulture));
        if (applyNumber)
        {
            writer.WriteAttributeString("applyNumberFormat", "1");
        }

        if (applyHeader)
        {
            writer.WriteAttributeString("applyFont", "1");
            writer.WriteAttributeString("applyFill", "1");
        }

        writer.WriteEndElement();
    }

    private static void WriteSheet(XmlWriter writer, QueryResult result)
    {
        var columnCount = Math.Max(result.Columns.Count, 1);
        var rowCount = result.Rows.Count + 1;
        writer.WriteStartDocument();
        writer.WriteStartElement("worksheet", SpreadsheetNs);

        writer.WriteStartElement("sheetViews");
        writer.WriteStartElement("sheetView");
        writer.WriteAttributeString("workbookViewId", "0");
        writer.WriteStartElement("pane");
        writer.WriteAttributeString("ySplit", "1");
        writer.WriteAttributeString("topLeftCell", "A2");
        writer.WriteAttributeString("activePane", "bottomLeft");
        writer.WriteAttributeString("state", "frozen");
        writer.WriteEndElement();
        writer.WriteEndElement();
        writer.WriteEndElement();

        writer.WriteStartElement("sheetFormatPr");
        writer.WriteAttributeString("defaultRowHeight", "15");
        writer.WriteEndElement();

        writer.WriteStartElement("cols");
        for (var index = 0; index < result.Columns.Count; index++)
        {
            writer.WriteStartElement("col");
            writer.WriteAttributeString("min", (index + 1).ToString(CultureInfo.InvariantCulture));
            writer.WriteAttributeString("max", (index + 1).ToString(CultureInfo.InvariantCulture));
            writer.WriteAttributeString("width", ColumnWidth(result, index).ToString(CultureInfo.InvariantCulture));
            writer.WriteAttributeString("customWidth", "1");
            writer.WriteEndElement();
        }

        writer.WriteEndElement();

        writer.WriteStartElement("sheetData");
        WriteRow(writer, 1, HeaderCells(result), header: true);
        for (var rowIndex = 0; rowIndex < result.Rows.Count; rowIndex++)
        {
            WriteRow(writer, rowIndex + 2, result.Rows[rowIndex], header: false);
        }

        writer.WriteEndElement();

        writer.WriteStartElement("autoFilter");
        writer.WriteAttributeString("ref", "A1:" + CellName(columnCount - 1, rowCount - 1));
        writer.WriteEndElement();

        writer.WriteEndElement();
        writer.WriteEndDocument();
    }

    private static IEnumerable<object?> HeaderCells(QueryResult result) =>
        result.Columns.Select(static column => (object?)column.Name);

    private static void WriteRow(XmlWriter writer, int rowNumber, IEnumerable<object?> cells, bool header)
    {
        writer.WriteStartElement("row");
        writer.WriteAttributeString("r", rowNumber.ToString(CultureInfo.InvariantCulture));
        var column = 0;
        foreach (var value in cells)
        {
            WriteCell(writer, column, rowNumber, value, header);
            column++;
        }

        writer.WriteEndElement();
    }

    private static void WriteCell(XmlWriter writer, int column, int row, object? value, bool header)
    {
        writer.WriteStartElement("c");
        writer.WriteAttributeString("r", CellName(column, row - 1));
        if (header)
        {
            writer.WriteAttributeString("s", "2");
            WriteInlineString(writer, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
            writer.WriteEndElement();
            return;
        }

        switch (value)
        {
            case null or DBNull:
                writer.WriteEndElement();
                return;
            case bool flag:
                writer.WriteAttributeString("t", "b");
                writer.WriteElementString("v", flag ? "1" : "0");
                writer.WriteEndElement();
                return;
            case DateTime date:
                writer.WriteAttributeString("s", "1");
                writer.WriteElementString("v", date.ToOADate().ToString(CultureInfo.InvariantCulture));
                writer.WriteEndElement();
                return;
            case DateTimeOffset offset:
                writer.WriteAttributeString("s", "1");
                writer.WriteElementString("v", offset.DateTime.ToOADate().ToString(CultureInfo.InvariantCulture));
                writer.WriteEndElement();
                return;
            case sbyte or byte or short or ushort or int or uint or long or ulong
                or float or double or decimal:
                writer.WriteElementString("v", Convert.ToString(value, CultureInfo.InvariantCulture));
                writer.WriteEndElement();
                return;
            default:
                WriteInlineString(writer, Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
                writer.WriteEndElement();
                return;
        }
    }

    private static void WriteInlineString(XmlWriter writer, string value)
    {
        writer.WriteAttributeString("t", "inlineStr");
        writer.WriteStartElement("is");
        writer.WriteStartElement("t");
        writer.WriteAttributeString("xml", "space", null, "preserve");
        writer.WriteString(value);
        writer.WriteEndElement();
        writer.WriteEndElement();
    }

    private static double ColumnWidth(QueryResult result, int columnIndex)
    {
        var width = result.Columns[columnIndex].Name.Length;
        for (var row = 0; row < Math.Min(result.Rows.Count, 200); row++)
        {
            var text = Convert.ToString(result.Rows[row][columnIndex], CultureInfo.InvariantCulture) ?? string.Empty;
            width = Math.Max(width, text.Length);
        }

        return Math.Clamp(width + 2, 8, 60);
    }

    private static string CellName(int column, int row)
    {
        var name = new StringBuilder();
        var value = column;
        do
        {
            name.Insert(0, (char)('A' + value % 26));
            value = value / 26 - 1;
        }
        while (value >= 0);

        return name.Append(row + 1).ToString();
    }
}
