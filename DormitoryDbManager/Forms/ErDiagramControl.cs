using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using DormitoryDbManager.Models;

namespace DormitoryDbManager.Forms;

public sealed class ErDiagramControl : Control
{
    private sealed class TableNode
    {
        public string Name { get; init; } = string.Empty;
        public List<ColumnMetadata> Columns { get; init; } = new();
        public RectangleF Bounds { get; set; }
    }

    private sealed class RelationEdge
    {
        public string ChildTable { get; init; } = string.Empty;
        public string ChildColumn { get; init; } = string.Empty;
        public string ParentTable { get; init; } = string.Empty;
        public string ParentColumn { get; init; } = string.Empty;
    }

    private const float CardWidth = 256f;
    private const float HeaderHeight = 34f;
    private const float RowHeight = 23f;
    private const float BottomPad = 8f;

    private readonly List<TableNode> _nodes = new();
    private readonly List<RelationEdge> _edges = new();

    private readonly Font _headerFont = new("Segoe UI", 9.5f, FontStyle.Bold);
    private readonly Font _colFont = new("Segoe UI", 8.5f, FontStyle.Regular);
    private readonly Font _colBoldFont = new("Segoe UI", 8.5f, FontStyle.Bold);
    private readonly Font _badgeFont = new("Segoe UI", 7.2f, FontStyle.Bold);
    private readonly Font _typeFont = new("Consolas", 7.8f, FontStyle.Regular);

    private float _zoom = 1.0f;
    private PointF _panOffset = new(24f, 24f);
    private string? _selectedTable;
    private string? _hoveredTable;
    private TableNode? _draggingNode;
    private PointF _dragNodeOffset;
    private bool _isPanning;
    private Point _lastMouseScreen;

    public event Action<string>? TableDoubleClicked;
    public event Action<float>? ZoomChanged;

    public ErDiagramControl()
    {
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = Color.FromArgb(248, 250, 252);
        Cursor = Cursors.Default;
    }

    public void SetSchemaData(Dictionary<string, List<ColumnMetadata>> schemaTables)
    {
        var previousPositions = _nodes.ToDictionary(n => n.Name, n => n.Bounds.Location, StringComparer.OrdinalIgnoreCase);

        _nodes.Clear();
        _edges.Clear();

        foreach (var (tableName, cols) in schemaTables.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            float height = HeaderHeight + Math.Max(1, cols.Count) * RowHeight + BottomPad;
            var loc = previousPositions.TryGetValue(tableName, out var prev) ? prev : PointF.Empty;
            _nodes.Add(new TableNode
            {
                Name = tableName,
                Columns = cols,
                Bounds = new RectangleF(loc.X, loc.Y, CardWidth, height)
            });

            foreach (var col in cols.Where(c => c.IsForeignKey && !string.IsNullOrWhiteSpace(c.ForeignTable)))
            {
                if (schemaTables.ContainsKey(col.ForeignTable!))
                {
                    _edges.Add(new RelationEdge
                    {
                        ChildTable = tableName,
                        ChildColumn = col.Name,
                        ParentTable = col.ForeignTable!,
                        ParentColumn = col.ForeignColumn ?? "id"
                    });
                }
            }
        }

        if (previousPositions.Count == 0 || previousPositions.Count != _nodes.Count)
        {
            AutoLayout();
        }
        else
        {
            Invalidate();
        }
    }

    public void AutoLayout()
    {
        if (_nodes.Count == 0)
        {
            Invalidate();
            return;
        }

        // Layer tables: root parent tables (few/no outgoing FKs) first, dependent tables in subsequent rows
        var outCount = _nodes.ToDictionary(n => n.Name, _ => 0, StringComparer.OrdinalIgnoreCase);
        var inCount = _nodes.ToDictionary(n => n.Name, _ => 0, StringComparer.OrdinalIgnoreCase);
        foreach (var e in _edges)
        {
            if (!e.ChildTable.Equals(e.ParentTable, StringComparison.OrdinalIgnoreCase))
            {
                if (outCount.ContainsKey(e.ChildTable)) outCount[e.ChildTable]++;
                if (inCount.ContainsKey(e.ParentTable)) inCount[e.ParentTable]++;
            }
        }

        var ordered = _nodes
            .OrderBy(n => outCount[n.Name])
            .ThenByDescending(n => inCount[n.Name])
            .ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int colsCount = Math.Max(2, Math.Min(4, (int)Math.Ceiling(Math.Sqrt(ordered.Count))));
        const float colGap = 86f;
        const float rowGap = 62f;

        var rowHeights = new Dictionary<int, float>();
        for (int i = 0; i < ordered.Count; i++)
        {
            int r = i / colsCount;
            rowHeights[r] = Math.Max(rowHeights.GetValueOrDefault(r, 0f), ordered[i].Bounds.Height);
        }

        float y = 20f;
        int prevRow = 0;
        for (int i = 0; i < ordered.Count; i++)
        {
            int r = i / colsCount;
            int c = i % colsCount;
            if (r > prevRow)
            {
                y += rowHeights[prevRow] + rowGap;
                prevRow = r;
            }
            float x = 20f + c * (CardWidth + colGap);
            ordered[i].Bounds = new RectangleF(x, y, CardWidth, ordered[i].Bounds.Height);
        }

        _panOffset = new PointF(24f, 24f);
        _zoom = 1.0f;
        ZoomChanged?.Invoke(_zoom);
        Invalidate();
    }

    public void ResetView()
    {
        _zoom = 1.0f;
        _panOffset = new PointF(24f, 24f);
        ZoomChanged?.Invoke(_zoom);
        Invalidate();
    }

    public void ExportToPng(string filePath)
    {
        if (_nodes.Count == 0)
            throw new InvalidOperationException("На схеме нет таблиц для экспорта.");

        float minX = _nodes.Min(n => n.Bounds.Left) - 40f;
        float minY = _nodes.Min(n => n.Bounds.Top) - 40f;
        float maxX = _nodes.Max(n => n.Bounds.Right) + 40f;
        float maxY = _nodes.Max(n => n.Bounds.Bottom) + 40f;

        int width = Math.Clamp((int)Math.Ceiling(maxX - minX), 400, 5000);
        int height = Math.Clamp((int)Math.Ceiling(maxY - minY), 300, 5000);

        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.FromArgb(248, 250, 252));
        DrawGridDots(g, width, height, 1f, new PointF(-minX, -minY));
        g.TranslateTransform(-minX, -minY);
        RenderDiagram(g);

        bmp.Save(filePath, ImageFormat.Png);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        _lastMouseScreen = e.Location;

        var worldPt = ScreenToWorld(e.Location);
        var hit = HitTestNode(worldPt);

        if (e.Button == MouseButtons.Left)
        {
            if (hit is not null)
            {
                _selectedTable = hit.Name;
                _draggingNode = hit;
                _dragNodeOffset = new PointF(worldPt.X - hit.Bounds.X, worldPt.Y - hit.Bounds.Y);
                Cursor = Cursors.SizeAll;
                Invalidate();
            }
            else
            {
                _selectedTable = null;
                _isPanning = true;
                Cursor = Cursors.Hand;
                Invalidate();
            }
        }
        else if (e.Button == MouseButtons.Middle)
        {
            _isPanning = true;
            Cursor = Cursors.Hand;
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_draggingNode is not null)
        {
            var worldPt = ScreenToWorld(e.Location);
            _draggingNode.Bounds = new RectangleF(
                worldPt.X - _dragNodeOffset.X,
                worldPt.Y - _dragNodeOffset.Y,
                _draggingNode.Bounds.Width,
                _draggingNode.Bounds.Height);
            Invalidate();
            return;
        }

        if (_isPanning)
        {
            float dx = e.X - _lastMouseScreen.X;
            float dy = e.Y - _lastMouseScreen.Y;
            _panOffset = new PointF(_panOffset.X + dx, _panOffset.Y + dy);
            _lastMouseScreen = e.Location;
            Invalidate();
            return;
        }

        var hit = HitTestNode(ScreenToWorld(e.Location));
        var hoverName = hit?.Name;
        if (!string.Equals(hoverName, _hoveredTable, StringComparison.OrdinalIgnoreCase))
        {
            _hoveredTable = hoverName;
            Cursor = hit is not null ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _draggingNode = null;
        _isPanning = false;
        var hit = HitTestNode(ScreenToWorld(e.Location));
        Cursor = hit is not null ? Cursors.Hand : Cursors.Default;
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        var hit = HitTestNode(ScreenToWorld(e.Location));
        if (hit is not null)
        {
            TableDoubleClicked?.Invoke(hit.Name);
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        float factor = e.Delta > 0 ? 1.12f : 0.89f;
        float nextZoom = Math.Clamp(_zoom * factor, 0.45f, 1.85f);
        if (Math.Abs(nextZoom - _zoom) < 0.001f)
            return;

        // Zoom towards cursor position
        var worldBefore = ScreenToWorld(e.Location);
        _zoom = nextZoom;
        _panOffset = new PointF(
            e.X - worldBefore.X * _zoom,
            e.Y - worldBefore.Y * _zoom);

        ZoomChanged?.Invoke(_zoom);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(BackColor);

        DrawGridDots(g, Width, Height, _zoom, _panOffset);

        if (_nodes.Count == 0)
        {
            using var msgBrush = new SolidBrush(UiTheme.TextMuted);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Подключитесь к базе данных для отображения ER-диаграммы схемы", UiTheme.SectionTitleFont, msgBrush, ClientRectangle, sf);
            return;
        }

        var state = g.Save();
        g.TranslateTransform(_panOffset.X, _panOffset.Y);
        g.ScaleTransform(_zoom, _zoom);
        RenderDiagram(g);
        g.Restore(state);
    }

    private void RenderDiagram(Graphics g)
    {
        var activeTable = _selectedTable ?? _hoveredTable;
        var nodeMap = _nodes.ToDictionary(n => n.Name, StringComparer.OrdinalIgnoreCase);

        // 1. Draw FK relationship curves underneath cards
        foreach (var edge in _edges)
        {
            if (!nodeMap.TryGetValue(edge.ChildTable, out var child) ||
                !nodeMap.TryGetValue(edge.ParentTable, out var parent))
                continue;

            bool highlighted = activeTable is not null &&
                (edge.ChildTable.Equals(activeTable, StringComparison.OrdinalIgnoreCase) ||
                 edge.ParentTable.Equals(activeTable, StringComparison.OrdinalIgnoreCase));

            DrawRelationEdge(g, child, parent, edge, highlighted);
        }

        // 2. Draw table cards
        foreach (var node in _nodes)
        {
            bool isSelected = string.Equals(node.Name, _selectedTable, StringComparison.OrdinalIgnoreCase);
            bool isHovered = string.Equals(node.Name, _hoveredTable, StringComparison.OrdinalIgnoreCase);
            DrawTableCard(g, node, isSelected, isHovered);
        }
    }

    private void DrawRelationEdge(Graphics g, TableNode child, TableNode parent, RelationEdge edge, bool highlighted)
    {
        float childY = GetColumnAnchorY(child, edge.ChildColumn);
        float parentY = GetColumnAnchorY(parent, edge.ParentColumn);

        PointF pStart, pEnd, c1, c2;
        if (child == parent)
        {
            pStart = new PointF(child.Bounds.Right, childY);
            pEnd = new PointF(child.Bounds.Right, parentY);
            c1 = new PointF(child.Bounds.Right + 55, childY - 25);
            c2 = new PointF(child.Bounds.Right + 55, parentY + 25);
        }
        else if (child.Bounds.Right + 24 < parent.Bounds.Left)
        {
            pStart = new PointF(child.Bounds.Right, childY);
            pEnd = new PointF(parent.Bounds.Left, parentY);
            float dx = Math.Max(45f, (pEnd.X - pStart.X) * 0.5f);
            c1 = new PointF(pStart.X + dx, pStart.Y);
            c2 = new PointF(pEnd.X - dx, pEnd.Y);
        }
        else if (parent.Bounds.Right + 24 < child.Bounds.Left)
        {
            pStart = new PointF(child.Bounds.Left, childY);
            pEnd = new PointF(parent.Bounds.Right, parentY);
            float dx = Math.Max(45f, (pStart.X - pEnd.X) * 0.5f);
            c1 = new PointF(pStart.X - dx, pStart.Y);
            c2 = new PointF(pEnd.X + dx, pEnd.Y);
        }
        else
        {
            bool exitRight = (child.Bounds.Left + child.Bounds.Width / 2f) >= (parent.Bounds.Left + parent.Bounds.Width / 2f);
            float x1 = exitRight ? child.Bounds.Right : child.Bounds.Left;
            float x2 = exitRight ? parent.Bounds.Right : parent.Bounds.Left;
            float offset = exitRight ? 52f : -52f;
            pStart = new PointF(x1, childY);
            pEnd = new PointF(x2, parentY);
            c1 = new PointF(x1 + offset, childY);
            c2 = new PointF(x2 + offset, parentY);
        }

        var lineColor = highlighted ? UiTheme.PrimaryBtn : Color.FromArgb(148, 163, 184);
        using var pen = new Pen(lineColor, highlighted ? 2.4f : 1.5f);
        g.DrawBezier(pen, pStart, c1, c2, pEnd);

        // Origin dot on FK side
        using var dotBrush = new SolidBrush(lineColor);
        g.FillEllipse(dotBrush, pStart.X - 3.5f, pStart.Y - 3.5f, 7f, 7f);

        // Arrowhead pointing to PK side
        var dir = new PointF(pEnd.X - c2.X, pEnd.Y - c2.Y);
        float len = MathF.Sqrt(dir.X * dir.X + dir.Y * dir.Y);
        if (len > 0.1f)
        {
            float ux = dir.X / len;
            float uy = dir.Y / len;
            float nx = -uy;
            float ny = ux;
            var tip = pEnd;
            var left = new PointF(tip.X - ux * 9f + nx * 4.5f, tip.Y - uy * 9f + ny * 4.5f);
            var right = new PointF(tip.X - ux * 9f - nx * 4.5f, tip.Y - uy * 9f - ny * 4.5f);
            g.FillPolygon(dotBrush, new[] { tip, left, right });
        }
    }

    private static float GetColumnAnchorY(TableNode node, string columnName)
    {
        int idx = node.Columns.FindIndex(c => c.Name.Equals(columnName, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
            return node.Bounds.Top + HeaderHeight * 0.5f;
        return node.Bounds.Top + HeaderHeight + idx * RowHeight + RowHeight * 0.5f;
    }

    private void DrawTableCard(Graphics g, TableNode node, bool isSelected, bool isHovered)
    {
        var rect = Rectangle.Round(node.Bounds);

        // Soft shadow
        var shadowRect = new Rectangle(rect.X + 3, rect.Y + 4, rect.Width, rect.Height);
        using (var shadowPath = UiTheme.CreateRoundedRectPath(shadowRect, 9))
        using (var shadowBrush = new SolidBrush(Color.FromArgb(20, 15, 23, 42)))
        {
            g.FillPath(shadowBrush, shadowPath);
        }

        // Card fill & border
        using var cardPath = UiTheme.CreateRoundedRectPath(rect, 9);
        using (var cardBrush = new SolidBrush(Color.White))
        {
            g.FillPath(cardBrush, cardPath);
        }

        // Header strip
        var prevClip = g.Clip;
        g.SetClip(cardPath);
        var hdrRect = new Rectangle(rect.X, rect.Y, rect.Width, (int)HeaderHeight);
        var hdrColor = isSelected ? UiTheme.PrimaryBtn : UiTheme.SidebarBg;
        using (var hdrBrush = new SolidBrush(hdrColor))
        {
            g.FillRectangle(hdrBrush, hdrRect);
        }

        using (var titleBrush = new SolidBrush(Color.White))
        using (var countBrush = new SolidBrush(Color.FromArgb(191, 219, 254)))
        {
            var sfLeft = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter };
            var sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
            g.DrawString(node.Name, _headerFont, titleBrush, new RectangleF(rect.X + 10, rect.Y, rect.Width - 52, HeaderHeight), sfLeft);
            g.DrawString($"{node.Columns.Count} кол.", _typeFont, countBrush, new RectangleF(rect.X + 10, rect.Y, rect.Width - 20, HeaderHeight), sfRight);
        }

        // Columns
        float y = rect.Y + HeaderHeight;
        for (int i = 0; i < node.Columns.Count; i++)
        {
            var col = node.Columns[i];
            if (i % 2 == 1)
            {
                using var altBrush = new SolidBrush(Color.FromArgb(248, 250, 252));
                g.FillRectangle(altBrush, rect.X, y, rect.Width, RowHeight);
            }

            float textX = rect.X + 10f;
            if (col.IsPrimaryKey || col.IsForeignKey)
            {
                string tag = col.IsPrimaryKey && col.IsForeignKey ? "PF" : (col.IsPrimaryKey ? "PK" : "FK");
                Color tagBg = col.IsPrimaryKey
                    ? Color.FromArgb(254, 243, 199)
                    : Color.FromArgb(219, 234, 254);
                Color tagFg = col.IsPrimaryKey
                    ? Color.FromArgb(180, 83, 9)
                    : Color.FromArgb(29, 78, 216);

                var badgeRect = new RectangleF(textX, y + 4f, 22f, RowHeight - 8f);
                using var bBrush = new SolidBrush(tagBg);
                using var tBrush = new SolidBrush(tagFg);
                using var bPath = UiTheme.CreateRoundedRectPath(Rectangle.Round(badgeRect), 4);
                g.FillPath(bBrush, bPath);
                var sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                g.DrawString(tag, _badgeFont, tBrush, badgeRect, sfCenter);
                textX += 27f;
            }

            using var nameBrush = new SolidBrush(UiTheme.TextMain);
            using var typeBrush = new SolidBrush(UiTheme.TextMuted);
            var sfL = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            var sfR = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };

            float typeWidth = 86f;
            float nameWidth = Math.Max(40f, rect.Right - 8f - typeWidth - textX);
            g.DrawString(col.Name, col.IsPrimaryKey ? _colBoldFont : _colFont, nameBrush, new RectangleF(textX, y, nameWidth, RowHeight), sfL);
            g.DrawString(col.FullSqlType, _typeFont, typeBrush, new RectangleF(rect.Right - 8f - typeWidth, y, typeWidth, RowHeight), sfR);

            y += RowHeight;
        }

        g.Clip = prevClip;

        var borderColor = isSelected
            ? UiTheme.PrimaryBtn
            : (isHovered ? UiTheme.AccentBlue : UiTheme.BorderColor);
        using var borderPen = new Pen(borderColor, isSelected || isHovered ? 2f : 1f);
        g.DrawPath(borderPen, cardPath);
    }

    private static void DrawGridDots(Graphics g, int width, int height, float zoom, PointF pan)
    {
        float step = Math.Max(14f, 24f * zoom);
        float startX = ((pan.X % step) + step) % step;
        float startY = ((pan.Y % step) + step) % step;

        using var dotBrush = new SolidBrush(Color.FromArgb(203, 213, 225));
        for (float x = startX; x < width; x += step)
        {
            for (float y = startY; y < height; y += step)
            {
                g.FillRectangle(dotBrush, x, y, 1.5f, 1.5f);
            }
        }
    }

    private TableNode? HitTestNode(PointF worldPt)
    {
        for (int i = _nodes.Count - 1; i >= 0; i--)
        {
            if (_nodes[i].Bounds.Contains(worldPt))
                return _nodes[i];
        }
        return null;
    }

    private PointF ScreenToWorld(Point screenPt)
    {
        return new PointF((screenPt.X - _panOffset.X) / _zoom, (screenPt.Y - _panOffset.Y) / _zoom);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _headerFont.Dispose();
            _colFont.Dispose();
            _colBoldFont.Dispose();
            _badgeFont.Dispose();
            _typeFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
