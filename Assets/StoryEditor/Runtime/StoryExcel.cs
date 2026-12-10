using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace VNStoryEditor
{
    public static class StoryExcel
    {
        private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace OfficeRelationships = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PackageRelationships = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly XNamespace ContentTypes = "http://schemas.openxmlformats.org/package/2006/content-types";
        private const string WorkbookPart = "xl/workbook.xml";
        private const string SpreadsheetContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.";
        private const string MaterialSheet = "素材占位";
        private const string LayoutSheet = "节点布局";
        private static readonly string[] LayoutHeader = { "VNovelizer 节点布局 v1", "行序", "节点 ID", "X", "Y" };
        private static readonly string[] MaterialHeader =
        {
            "VNovelizer 素材占位 v1", "行序", "节点 ID", "类别", "需求名", "制作说明", "临时素材", "成品素材",
            "延迟秒数", "淡入秒数", "命令位置", "已应用内容", "草稿对应章节文件名"
        };

        public static IReadOnlyList<StoryDocument> Import(Stream source, string fileName)
        {
            string workbookName = Path.GetFileNameWithoutExtension(fileName);
            var chapters = new List<StoryDocument>();
            var materials = new List<string[]>();
            var layout = new List<string[]>();
            foreach (var sheet in ReadSheets(source))
            {
                if (sheet.Rows.Count == 0)
                    continue;
                if (sheet.Rows[0].SequenceEqual(MaterialHeader))
                {
                    materials.AddRange(sheet.Rows.Skip(1));
                    continue;
                }
                if (sheet.Rows[0].SequenceEqual(LayoutHeader))
                {
                    layout.AddRange(sheet.Rows.Skip(1));
                    continue;
                }
                int[] columns = FindColumns(sheet.Rows[0], StoryDocument.Columns);
                if (columns.Any(column => column < 0))
                    continue;

                var chapter = new StoryDocument(workbookName, sheet.Name);
                foreach (string[] cells in sheet.Rows.Skip(1))
                {
                    var row = new StoryRow();
                    bool hasValue = false;
                    for (int field = 0; field < columns.Length; field++)
                    {
                        string value = CellAt(cells, columns[field]);
                        row[(StoryField)field] = value;
                        hasValue |= value.Length > 0;
                    }
                    if (hasValue)
                        chapter.Rows.Add(row);
                }
                chapters.Add(chapter);
            }

            if (chapters.Count == 0)
                throw new InvalidDataException("Excel 中没有包含 ID 至 Note 全部剧本列的工作表。");

            if (chapters.Count > 1)
            {
                // The workbook file name identifies a single chapter; a combined book uses its tabs.
                for (int index = 0; index < chapters.Count; index++)
                {
                    StoryDocument imported = chapters[index];
                    var chapter = new StoryDocument(imported.WorksheetName, imported.WorksheetName);
                    chapter.Rows.AddRange(imported.Rows);
                    chapters[index] = chapter;
                }
            }
            foreach (string[] row in materials)
                RestoreMaterial(chapters, row);
            foreach (string[] cells in layout)
            {
                StoryRow row = FindMetadataRow(chapters, cells);
                if (row != null && TryGraphCoordinate(CellAt(cells, 3), out float x) &&
                    TryGraphCoordinate(CellAt(cells, 4), out float y))
                    row.GraphPosition = (x, y);
            }
            if (chapters.Count == 1)
            {
                string draftChapterName = materials.Select(row => CellAt(row, 12)).FirstOrDefault(name => name.Length > 0);
                if (!string.IsNullOrEmpty(draftChapterName))
                {
                    var restored = new StoryDocument(draftChapterName, chapters[0].WorksheetName);
                    restored.Rows.AddRange(chapters[0].Rows);
                    chapters[0] = restored;
                }
            }
            return chapters;
        }

        private static void RestoreMaterial(List<StoryDocument> chapters, string[] cells)
        {
            if (cells.All(string.IsNullOrEmpty)) return;
            string sheet = CellAt(cells, 0);
            string node = CellAt(cells, 2);
            StoryRow row = FindMetadataRow(chapters, cells);
            if (row == null || !Enum.TryParse(CellAt(cells, 3), out StoryMaterialKind kind) || !Enum.IsDefined(typeof(StoryMaterialKind), kind) ||
                !StoryMaterials.TrySeconds(CellAt(cells, 8), out double delay) || !StoryMaterials.TrySeconds(CellAt(cells, 9), out double fade) ||
                !int.TryParse(CellAt(cells, 10), NumberStyles.Integer, CultureInfo.InvariantCulture, out int slot))
                throw new InvalidDataException($"素材占位表中的记录无法匹配 {sheet} 的节点 ID {node}。");
            row.Materials.Add(new StoryMaterialCue
            {
                Kind = kind, Key = CellAt(cells, 4), Brief = CellAt(cells, 5), Temporary = CellAt(cells, 6), Final = CellAt(cells, 7),
                Delay = delay, Fade = fade, Slot = slot, Applied = CellAt(cells, 11)
            });
        }

        private static StoryRow FindMetadataRow(List<StoryDocument> chapters, string[] cells)
        {
            string sheet = CellAt(cells, 0);
            string node = CellAt(cells, 2);
            StoryDocument chapter = chapters.Find(item => item.WorksheetName == sheet);
            if (chapter == null && chapters.Count == 1) chapter = chapters[0];
            if (chapter == null) return null;
            if (int.TryParse(CellAt(cells, 1), NumberStyles.None, CultureInfo.InvariantCulture, out int index) &&
                index < chapter.Rows.Count && chapter.Rows[index][StoryField.ID] == node)
                return chapter.Rows[index];
            var matching = chapter.Rows.Where(item => item[StoryField.ID] == node).Take(2).ToArray();
            return matching.Length == 1 ? matching[0] : null;
        }

        private static bool TryGraphCoordinate(string value, out float coordinate) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out coordinate) && Math.Abs(coordinate) <= 10000000f;

        public static IReadOnlyDictionary<string, string> ReadSpeakerMap(Stream source)
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal) { ["pb"] = "旁白" };
            var sheet = ReadSheets(source).FirstOrDefault();
            if (sheet.Rows == null || sheet.Rows.Count == 0)
                return map;

            int[] columns = FindColumns(sheet.Rows[0], new[] { "Type", "Name" });
            if (columns.Any(column => column < 0))
                return map;

            foreach (string[] row in sheet.Rows.Skip(1))
            {
                string type = CellAt(row, columns[0]).Trim();
                string name = CellAt(row, columns[1]).Trim();
                if (type.Length > 0 && name.Length > 0)
                    map[type] = name;
            }
            return map;
        }

        public static void Export(StoryDocument chapter, Stream output, bool draft = false)
        {
            string first = SafeWorksheetName(chapter.WorksheetName);
            var rows = new List<IReadOnlyList<string>> { StoryDocument.Columns };
            var metadata = new List<IReadOnlyList<string>> { MaterialHeader };
            var layout = new List<IReadOnlyList<string>> { LayoutHeader };
            for (int index = 0; index < chapter.Rows.Count; index++)
            {
                StoryRow row = chapter.Rows[index];
                rows.Add(Enumerable.Range(0, StoryDocument.Columns.Count).Select(column => row[(StoryField)column]).ToArray());
                if (row.GraphPosition is { } position)
                    layout.Add(new[] { first, index.ToString(CultureInfo.InvariantCulture), row[StoryField.ID],
                        position.X.ToString("R", CultureInfo.InvariantCulture), position.Y.ToString("R", CultureInfo.InvariantCulture) });
                foreach (StoryMaterialCue cue in row.Materials)
                    metadata.Add(new[] { first, index.ToString(CultureInfo.InvariantCulture), row[StoryField.ID], cue.Kind.ToString(),
                        cue.Key, cue.Brief, cue.Temporary, cue.Final, StoryMaterials.Seconds(cue.Delay), StoryMaterials.Seconds(cue.Fade),
                        cue.Slot.ToString(CultureInfo.InvariantCulture), cue.Applied, draft ? chapter.ChapterName : "" });
            }
            var sheets = new List<(string Name, IReadOnlyList<IReadOnlyList<string>> Rows, int[] Widths)> { (first, rows, null) };
            if (metadata.Count > 1)
                sheets.Add((first == MaterialSheet ? MaterialSheet + "记录" : MaterialSheet, metadata, null));
            if (layout.Count > 1)
                sheets.Add((first == LayoutSheet ? LayoutSheet + "记录" : LayoutSheet, layout, null));
            WriteWorkbook(output, sheets);
        }

        public static int ExportMaterialRequests(IEnumerable<StoryDocument> chapters, Stream output,
            Func<StoryMaterialKind, string, bool> available)
        {
            var usages = StoryMaterials.All(chapters).Select(location => (location, chapter: location.Chapter,
                row: location.Chapter.Rows[location.Row], cue: location.Chapter.Rows[location.Row].Materials[location.Cue])).ToList();
            var rows = new List<IReadOnlyList<string>> { new[] { "类别", "需求名", "制作说明", "节点及触发时机", "已有临时素材", "已有成品", "状态" } };
            foreach (var group in usages.GroupBy(usage => (usage.cue.Kind, usage.cue.Key)))
            {
                if (group.All(usage => StoryMaterials.IsReady(usage.row, usage.cue, available))) continue;
                string locations = string.Join("\n", group.Select(usage =>
                    $"{usage.chapter.ChapterName} / ID {usage.row[StoryField.ID]}（{StoryMaterials.Timing(usage.cue)}）").Distinct());
                rows.Add(new[] { StoryMaterials.KindName(group.Key.Kind), group.Key.Key,
                    string.Join("\n", group.Select(usage => usage.cue.Brief).Distinct()), locations,
                    string.Join("、", group.Select(usage => usage.cue.Temporary).Where(name => name.Length > 0).Distinct()),
                    string.Join("、", group.Select(usage => usage.cue.Final).Where(name => name.Length > 0 && available(group.Key.Kind, name)).Distinct()),
                    group.Any(usage => usage.cue.Final.Length > 0 && !available(usage.cue.Kind, usage.cue.Final)) ? "成品未在资源目录" :
                    group.Any(usage => !StoryMaterials.HasBinding(usage.row, usage.cue)) ? "绑定位置已变动" :
                    group.Any(usage => StoryMaterials.IsReady(usage.row, usage.cue, available)) ? "已有成品，其他节点待绑定" : "待绑定成品" });
            }
            WriteWorkbook(output, new[] { ("素材需求清单", (IReadOnlyList<IReadOnlyList<string>>)rows, new[] { 12, 24, 46, 58, 26, 26, 22 }) });
            return rows.Count - 1;
        }

        private static void WriteWorkbook(Stream output,
            IReadOnlyList<(string Name, IReadOnlyList<IReadOnlyList<string>> Rows, int[] Widths)> sheets)
        {
            bool includeStyles = sheets.Any(sheet => sheet.Widths != null);
            using (var zip = new ZipArchive(output, ZipArchiveMode.Create, true))
            {
                string[] parts = Enumerable.Range(1, sheets.Count).Select(index => $"xl/worksheets/sheet{index}.xml").ToArray();
                WriteXml(zip, "[Content_Types].xml", new XElement(ContentTypes + "Types",
                    new XElement(ContentTypes + "Default", new XAttribute("Extension", "rels"),
                        new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                    new XElement(ContentTypes + "Default", new XAttribute("Extension", "xml"),
                        new XAttribute("ContentType", "application/xml")),
                    ContentOverride(WorkbookPart, "sheet.main+xml"), parts.Select(part => ContentOverride(part, "worksheet+xml")),
                    includeStyles ? ContentOverride("xl/styles.xml", "styles+xml") : null));
                WriteXml(zip, "_rels/.rels", Relationships("officeDocument", WorkbookPart));
                WriteXml(zip, "xl/_rels/workbook.xml.rels", new XElement(PackageRelationships + "Relationships",
                    parts.Select((part, index) => Relationship("worksheet", part.Substring(3), index + 1)),
                    includeStyles ? Relationship("styles", "styles.xml", parts.Length + 1) : null));
                if (includeStyles) WriteXml(zip, "xl/styles.xml", RequestStyles());
                WriteXml(zip, WorkbookPart, new XElement(Spreadsheet + "workbook",
                    new XAttribute(XNamespace.Xmlns + "r", OfficeRelationships.NamespaceName),
                    new XElement(Spreadsheet + "sheets", sheets.Select((sheet, index) => new XElement(Spreadsheet + "sheet",
                        new XAttribute("name", sheet.Name), new XAttribute("sheetId", index + 1),
                        new XAttribute(OfficeRelationships + "id", $"rId{index + 1}"))))));

                for (int index = 0; index < sheets.Count; index++)
                {
                    var sheet = sheets[index];
                    XElement widths = sheet.Widths == null ? null : new XElement(Spreadsheet + "cols", sheet.Widths.Select((width, column) =>
                        new XElement(Spreadsheet + "col", new XAttribute("min", column + 1), new XAttribute("max", column + 1),
                            new XAttribute("width", width), new XAttribute("customWidth", 1))));
                    WriteXml(zip, parts[index], new XElement(Spreadsheet + "worksheet",
                        new XElement(Spreadsheet + "sheetViews", new XElement(Spreadsheet + "sheetView",
                            new XAttribute("workbookViewId", 0), new XElement(Spreadsheet + "pane",
                                new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"),
                                new XAttribute("activePane", "bottomLeft"), new XAttribute("state", "frozen")))), widths,
                        new XElement(Spreadsheet + "sheetData", sheet.Rows.Select((row, line) => WriteRow(line + 1, row, sheet.Widths)))));
                }
            }
        }

        private static XElement RequestStyles()
        {
            XNamespace ns = Spreadsheet;
            return new XElement(ns + "styleSheet",
                new XElement(ns + "fonts", new XAttribute("count", 2),
                    new XElement(ns + "font", new XElement(ns + "sz", new XAttribute("val", 11))),
                    new XElement(ns + "font", new XElement(ns + "b"), new XElement(ns + "sz", new XAttribute("val", 11)),
                        new XElement(ns + "color", new XAttribute("rgb", "FFFFFFFF")))),
                new XElement(ns + "fills", new XAttribute("count", 3),
                    new XElement(ns + "fill", new XElement(ns + "patternFill", new XAttribute("patternType", "none"))),
                    new XElement(ns + "fill", new XElement(ns + "patternFill", new XAttribute("patternType", "gray125"))),
                    new XElement(ns + "fill", new XElement(ns + "patternFill", new XAttribute("patternType", "solid"),
                        new XElement(ns + "fgColor", new XAttribute("rgb", "FF24435D"))))),
                new XElement(ns + "borders", new XAttribute("count", 1), new XElement(ns + "border")),
                new XElement(ns + "cellStyleXfs", new XAttribute("count", 1), new XElement(ns + "xf")),
                new XElement(ns + "cellXfs", new XAttribute("count", 3), new XElement(ns + "xf", new XAttribute("xfId", 0)),
                    new XElement(ns + "xf", new XAttribute("xfId", 0), new XAttribute("fontId", 1), new XAttribute("fillId", 2),
                        new XAttribute("applyFont", 1), new XAttribute("applyFill", 1)),
                    new XElement(ns + "xf", new XAttribute("xfId", 0), new XAttribute("applyAlignment", 1),
                        new XElement(ns + "alignment", new XAttribute("vertical", "top"), new XAttribute("wrapText", 1)))),
                new XElement(ns + "cellStyles", new XAttribute("count", 1),
                    new XElement(ns + "cellStyle", new XAttribute("name", "Normal"), new XAttribute("xfId", 0), new XAttribute("builtinId", 0))));
        }

        private static IEnumerable<(string Name, List<string[]> Rows)> ReadSheets(Stream source)
        {
            using (var zip = new ZipArchive(source, ZipArchiveMode.Read, true))
            {
                XElement book = ReadXml(zip, WorkbookPart);
                XElement relationships = ReadXml(zip, "xl/_rels/workbook.xml.rels");
                var parts = relationships.Elements().Where(item => item.Attribute("TargetMode")?.Value != "External")
                    .ToDictionary(item => (string)item.Attribute("Id"), item => item, StringComparer.Ordinal);

                XElement sharedStringsPart = parts.Values.FirstOrDefault(item =>
                    ((string)item.Attribute("Type") ?? "").EndsWith("/sharedStrings", StringComparison.Ordinal));
                string[] sharedStrings = sharedStringsPart == null ? Array.Empty<string>() :
                    ReadXml(zip, WorkbookTarget(sharedStringsPart)).Elements().Select(ReadString).ToArray();

                XNamespace ns = book.Name.Namespace;
                XElement sheets = book.Element(ns + "sheets");
                if (sheets == null)
                    yield break;

                foreach (XElement sheet in sheets.Elements(ns + "sheet"))
                {
                    string id = sheet.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "id")?.Value;
                    if (id == null || !parts.TryGetValue(id, out XElement part) ||
                        !((string)part.Attribute("Type") ?? "").EndsWith("/worksheet", StringComparison.Ordinal))
                        continue;
                    XElement worksheet = ReadXml(zip, WorkbookTarget(part));
                    XNamespace sheetNs = worksheet.Name.Namespace;
                    var rows = new List<string[]>();
                    XElement data = worksheet.Element(sheetNs + "sheetData");
                    if (data != null)
                    {
                        foreach (XElement row in data.Elements(sheetNs + "row"))
                            rows.Add(ReadRow(row, sharedStrings));
                    }
                    yield return ((string)sheet.Attribute("name") ?? "剧本", rows);
                }
            }
        }

        private static string[] ReadRow(XElement row, string[] sharedStrings)
        {
            XNamespace ns = row.Name.Namespace;
            var values = new List<string>();
            int nextColumn = 0;
            foreach (XElement cell in row.Elements(ns + "c"))
            {
                string reference = (string)cell.Attribute("r");
                int column = reference == null ? nextColumn : ColumnIndex(reference);
                string type = (string)cell.Attribute("t");
                string value = (string)cell.Element(ns + "v") ?? string.Empty;
                switch (type)
                {
                    case "s":
                        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ||
                            id >= sharedStrings.Length)
                            throw new InvalidDataException($"Excel 单元格 {reference} 的共享字符串索引无效。");
                        value = sharedStrings[id];
                        break;
                    case "inlineStr":
                        XElement inline = cell.Element(ns + "is");
                        value = inline == null ? string.Empty : ReadString(inline);
                        break;
                    case "str":
                        value = DecodeText(value);
                        break;
                    case "b":
                        value = value == "1" ? "true" : "false";
                        break;
                }
                while (values.Count <= column)
                    values.Add(string.Empty);
                values[column] = value;
                nextColumn = column + 1;
            }
            return values.ToArray();
        }

        private static string ReadString(XElement element)
        {
            XNamespace ns = element.Name.Namespace;
            return string.Concat(element.Elements().Select(child =>
                child.Name == ns + "t" ? DecodeText(child.Value) :
                child.Name == ns + "r" ? DecodeText((string)child.Element(ns + "t") ?? "") : ""));
        }

        private static string DecodeText(string value) => Regex.Replace(value, "_x([0-9a-fA-F]{4})_",
            match => ((char)int.Parse(match.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString());

        private static string EncodeText(string value)
        {
            string escaped = Regex.Replace(value, "_x[0-9a-fA-F]{4}_", match => "_x005F_" + match.Value.Substring(1));
            return Regex.Replace(escaped, "[\x00-\x08\x0B\x0C\x0E-\x1F\uFFFE\uFFFF]", match =>
                $"_x{((int)match.Value[0]).ToString("X4", CultureInfo.InvariantCulture)}_");
        }

        private static int ColumnIndex(string reference)
        {
            int column = 0;
            foreach (char character in reference)
            {
                if (character < 'A' || character > 'Z')
                    break;
                column = column * 26 + character - 'A' + 1;
                if (column > 16384)
                    break;
            }
            if (column < 1 || column > 16384)
                throw new InvalidDataException($"Excel 单元格地址无效（{reference}）。");
            return column - 1;
        }

        private static int[] FindColumns(string[] header, IReadOnlyList<string> fields) => fields
            .Select(field => Array.FindIndex(header, value => string.Equals(value.Trim(), field, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        private static string CellAt(string[] row, int column) => column < row.Length ? row[column] : string.Empty;

        private static XElement WriteRow(int rowNumber, IReadOnlyList<string> values, int[] widths)
        {
            var row = new XElement(Spreadsheet + "row", new XAttribute("r", rowNumber));
            int style = widths == null ? 0 : rowNumber == 1 ? 1 : 2;
            if (style != 0)
            {
                int lines = rowNumber == 1 ? 1 : values.Select((value, column) => value.Split('\n').Sum(line =>
                    Math.Max(1, (line.Sum(character => character >= 0x2E80 ? 2 : 1) + widths[column] - 3) / (widths[column] - 2)))).Max();
                row.Add(new XAttribute("ht", Math.Min(400, 5 + lines * 17)), new XAttribute("customHeight", 1));
            }
            row.Add(values.Select((value, column) => value.Length == 0 && style != 1 ? null : new XElement(Spreadsheet + "c",
                new XAttribute("r", $"{(char)('A' + column)}{rowNumber.ToString(CultureInfo.InvariantCulture)}"),
                style == 0 ? null : new XAttribute("s", style), new XAttribute("t", "inlineStr"),
                new XElement(Spreadsheet + "is", new XElement(Spreadsheet + "t",
                    new XAttribute(XNamespace.Xml + "space", "preserve"), EncodeText(value))))));
            return row;
        }

        private static string SafeWorksheetName(string name)
        {
            string clean = Regex.Replace(name, @"[\[\]:*?/\\\x00-\x1F]", " ").Trim().Trim('\'');
            if (clean.Length > 31)
                clean = clean.Substring(0, char.IsHighSurrogate(clean[30]) ? 30 : 31).TrimEnd('\'');
            return string.IsNullOrWhiteSpace(clean) || clean.Equals("History", StringComparison.OrdinalIgnoreCase) ? "剧本" : clean;
        }

        private static string WorkbookTarget(XElement relationship)
        {
            var workbookUri = new Uri("https://workbook.invalid/" + WorkbookPart);
            var part = new Uri(workbookUri, (string)relationship.Attribute("Target"));
            if (part.Host != workbookUri.Host || part.Scheme != workbookUri.Scheme || part.Query.Length > 0 || part.Fragment.Length > 0)
                throw new InvalidDataException("Excel 工作表引用必须位于工作簿内部。");
            return Uri.UnescapeDataString(part.AbsolutePath.TrimStart('/'));
        }

        private static XElement ContentOverride(string part, string type) => new XElement(ContentTypes + "Override",
            new XAttribute("PartName", "/" + part), new XAttribute("ContentType", SpreadsheetContentType + type));

        private static XElement Relationships(string type, string target) => new XElement(PackageRelationships + "Relationships",
            Relationship(type, target, 1));

        private static XElement Relationship(string type, string target, int id) => new XElement(PackageRelationships + "Relationship",
            new XAttribute("Id", $"rId{id}"), new XAttribute("Type", OfficeRelationships.NamespaceName + "/" + type),
            new XAttribute("Target", target));

        private static XElement ReadXml(ZipArchive zip, string part)
        {
            ZipArchiveEntry entry = zip.GetEntry(part) ?? throw new InvalidDataException($"Excel 工作簿缺少 {part}。");
            using (Stream stream = entry.Open())
                return XElement.Load(stream, LoadOptions.PreserveWhitespace);
        }

        private static void WriteXml(ZipArchive zip, string part, XElement element)
        {
            using (Stream stream = zip.CreateEntry(part).Open())
            using (XmlWriter writer = XmlWriter.Create(stream, new XmlWriterSettings
            {
                Encoding = new UTF8Encoding(false),
                NewLineHandling = NewLineHandling.Entitize
            }))
                element.Save(writer);
        }
    }
}
