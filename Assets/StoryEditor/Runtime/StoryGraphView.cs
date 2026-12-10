using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace VNStoryEditor
{
    public sealed class StoryGraphView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        private const float CardWidth = 244;
        private const float CardHeight = 105;
        private const float LaneStep = 286;
        private const float LevelStep = 182;
        private static readonly Color Ink = new Color32(234, 239, 248, 255);
        private static readonly Color Muted = new Color32(161, 175, 198, 255);
        private static readonly Color Default = new Color32(38, 51, 73, 255);
        private static readonly Color Selected = new Color32(66, 67, 113, 255);
        private static readonly Color DropHighlight = new Color32(42, 109, 105, 255);
        private static readonly Color Dialogue = new Color32(158, 146, 251, 255);
        private static readonly Color Branch = new Color32(93, 212, 179, 255);
        private static readonly Color Alternate = new Color32(236, 184, 102, 255);

        public RectTransform content;
        public TMP_Text scaleText;
        public GameObject empty;

        private TMP_FontAsset font;
        private StoryDocument chapter;
        private Action<int> select;
        private Action<StoryFlow.Link, bool> follow;
        private Action<int, int, bool> reorder;
        private Action<string> report;
        private Func<StoryRow, int> countPending;
        private Vector2[] points = Array.Empty<Vector2>();
        private Image[] backgrounds = Array.Empty<Image>();
        private RectTransform[] portalCards = Array.Empty<RectTransform>();
        private List<StoryFlow.Link> graphLinks;
        private StoryFlow.Link[] graphPortals;
        private readonly List<(StoryFlow.Link Edge, int Target, float Offset, RectTransform Label)> edgeViews =
            new List<(StoryFlow.Link, int, float, RectTransform)>();
        private StoryGraphLines wire;
        private StoryGraphLines.Stroke[] strokes = Array.Empty<StoryGraphLines.Stroke>();
        private int selected = -1;
        private int draggedNode = -1;
        private int dropTarget = -1;
        private bool sorting;
        private bool dropAfter;
        private PointerEventData sortPointer;
        private Vector2 dragStart;
        private Vector2 dragOffset;
        private float zoom = 1;
        private float halfWidth;
        private float top;
        private float bottom;
        private RectTransform Viewport => (RectTransform)transform;

        internal void Initialize(TMP_FontAsset fontAsset, Action<int> selectNode, Action<StoryFlow.Link, bool> followEdge,
            Func<StoryRow, int> pendingMaterials, Action<int, int, bool> reorderNode, Action<string> reportStatus)
        {
            font = fontAsset;
            select = selectNode;
            follow = followEdge;
            countPending = pendingMaterials;
            reorder = reorderNode;
            report = reportStatus;
        }

        internal void Draw(StoryDocument document, int selection, bool resetCamera)
        {
            chapter = document;
            selected = selection;
            draggedNode = dropTarget = -1;
            sortPointer = null;
            edgeViews.Clear();
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                GameObject old = content.GetChild(i).gameObject;
                old.SetActive(false);
                Destroy(old);
            }

            int count = chapter?.Rows.Count ?? 0;
            empty.SetActive(count == 0);
            backgrounds = new Image[count];
            if (count == 0)
            {
                empty.GetComponent<TMP_Text>().text = chapter == null
                    ? "新建或导入剧本后，在这里编辑节点。"
                    : "本章没有节点。点击「新增节点」开始编辑。";
                points = Array.Empty<Vector2>();
                halfWidth = top = bottom = 0;
                return;
            }

            graphLinks = StoryFlow.Read(chapter);
            graphPortals = graphLinks.Where(edge => edge.Target < 0).ToArray();
            var outgoing = graphLinks.ToLookup(edge => edge.Source);
            portalCards = new RectTransform[graphPortals.Length];
            points = LayoutCards(chapter, graphLinks, graphPortals);
            var portalIndices = graphPortals.Select((edge, index) => (edge, index)).ToDictionary(item => item.edge, item => count + item.index);

            var lineRect = MakeRect(content, "流程连线", Vector2.zero, Vector2.zero, new Vector2(0.5f, 1));
            lineRect.gameObject.AddComponent<CanvasRenderer>();
            wire = lineRect.gameObject.AddComponent<StoryGraphLines>();
            wire.raycastTarget = false;
            foreach (var group in outgoing)
            {
                StoryFlow.Link[] groupLinks = group.ToArray();
                for (int index = 0; index < groupLinks.Length; index++)
                {
                    StoryFlow.Link edge = groupLinks[index];
                    float offset = (index - (groupLinks.Length - 1) * 0.5f) * Mathf.Min(38, CardWidth / (groupLinks.Length + 1));
                    int target = edge.Target >= 0 ? edge.Target : portalIndices[edge];
                    RectTransform label = !string.IsNullOrEmpty(edge.Label) && edge.Type != StoryFlow.Kind.End
                        ? AddEdgeLabel(edge, edge.Label, EdgeColor(edge.Type), edge.Type == StoryFlow.Kind.Choice || edge.BranchCandidate)
                        : null;
                    edgeViews.Add((edge, target, offset, label));
                }
            }
            strokes = new StoryGraphLines.Stroke[edgeViews.Count];
            UpdateWires();

            for (int i = 0; i < count; i++)
            {
                StoryRow row = chapter.Rows[i];
                int node = i;
                StoryFlow.Link[] exits = outgoing[node].ToArray();
                StoryFlow.NodeKind kind = StoryFlow.ReadNodeKind(row);
                bool isChoice = kind == StoryFlow.NodeKind.Choice;
                Color stripe = isChoice ? Branch : kind == StoryFlow.NodeKind.Condition || kind == StoryFlow.NodeKind.Jump ? Alternate : Dialogue;
                string title = $"{row[StoryField.ID]}  {row[StoryField.Speaker]}".Trim();
                var choices = isChoice ? exits.Where(edge => edge.Type == StoryFlow.Kind.Choice).ToArray() : Array.Empty<StoryFlow.Link>();
                string contentText = choices.Length > 0 ? string.Join("   /   ", choices.Select(edge => edge.Label)) : row[StoryField.Text];
                string detail = StoryFlow.NodeKindLabel(kind);
                if (isChoice) detail += choices.Length > 0 ? $" · {choices.Length} 条分支" : " · 待添加选项";
                else if (kind == StoryFlow.NodeKind.Jump && !exits.Any(edge => edge.Type == StoryFlow.Kind.Jump)) detail += " · 待配置目标";
                else if (row[StoryField.Command].Length > 0) detail += " · " + row[StoryField.Command];
                int pending = countPending(row);
                if (pending > 0) detail = $"待素材 {pending} · {detail}";
                backgrounds[node] = Card(title, contentText, detail, points[node], stripe, () => select(node));
            }

            foreach (StoryFlow.Link portal in graphPortals)
            {
                string title = string.IsNullOrEmpty(portal.Chapter) ?
                    (string.IsNullOrEmpty(portal.ID) ? portal.Type == StoryFlow.Kind.Choice ? "选项动作" : portal.Label : $"找不到 ID {portal.ID}") :
                    portal.Chapter;
                string label = string.IsNullOrEmpty(portal.Chapter) ? portal.Action :
                    string.IsNullOrEmpty(portal.ID) ? "从章节开头播放" : $"跳到 ID {portal.ID}";
                int positionIndex = portalIndices[portal];
                portalCards[positionIndex - count] = Card(title, label, string.IsNullOrEmpty(portal.Chapter) ? "流程" : "跨章目标",
                    points[positionIndex], Alternate, () => follow(portal, true)).rectTransform;
            }
            SetSelection(selection);
            if (resetCamera) Focus(Mathf.Clamp(selection, 0, count - 1), true);
        }

        internal void SetSelection(int index)
        {
            if (selected >= 0 && selected < backgrounds.Length) backgrounds[selected].color = Default;
            selected = index;
            if (selected >= 0 && selected < backgrounds.Length) backgrounds[selected].color = Selected;
        }

        internal void Focus(int index, bool resetZoom = false)
        {
            if (index < 0 || index >= points.Length) return;
            if (resetZoom) SetZoom(1, Vector2.zero);
            Vector2 point = points[index] * zoom;
            content.anchoredPosition = new Vector2(-point.x, -Mathf.Min(Viewport.rect.height * 0.38f, 235) - point.y);
            Constrain();
        }

        public void ZoomIn() => SetZoom(zoom * 1.18f, new Vector2(0, -Viewport.rect.height / 2));
        public void ZoomOut() => SetZoom(zoom / 1.18f, new Vector2(0, -Viewport.rect.height / 2));
        public void CenterSelection() => Focus(selected, true);

        public void OnBeginDrag(PointerEventData data)
        {
            if (data.button != PointerEventData.InputButton.Left || !TryGraphPoint(data, data.pressPosition, out Vector2 start)) return;
            GameObject pressed = data.pointerPressRaycast.gameObject;
            draggedNode = Array.FindIndex(backgrounds, card => card.gameObject == pressed);
            if (draggedNode < 0) return;
            sorting = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            dragStart = points[draggedNode];
            dragOffset = dragStart - start;
            select(draggedNode);
            if (sorting)
            {
                sortPointer = data;
                report("拖到目标节点的上半部或下半部，放在它前面或后面。");
            }
            else backgrounds[draggedNode].rectTransform.SetAsLastSibling();
        }

        public void OnDrag(PointerEventData data)
        {
            if (data.button == PointerEventData.InputButton.Right || points.Length == 0) return;
            if (draggedNode >= 0)
            {
                if (sorting) UpdateDropTarget(data);
                else if (TryGraphPoint(data, data.position, out Vector2 pointer)) MoveCard(draggedNode, pointer + dragOffset);
                return;
            }
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Viewport, data.position, data.pressEventCamera, out Vector2 now);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Viewport, data.position - data.delta, data.pressEventCamera, out Vector2 before);
            content.anchoredPosition += now - before;
            Constrain();
        }

        public void OnEndDrag(PointerEventData data)
        {
            int source = draggedNode;
            if (source < 0) return;
            sortPointer = null;
            if (sorting) UpdateDropTarget(data);
            draggedNode = -1;
            if (!sorting)
            {
                chapter.Rows[source].GraphPosition = (points[source].x, points[source].y);
                points = LayoutCards(chapter, graphLinks, graphPortals);
                for (int i = 0; i < backgrounds.Length; i++) backgrounds[i].rectTransform.anchoredPosition = points[i];
                for (int i = 0; i < portalCards.Length; i++) portalCards[i].anchoredPosition = points[backgrounds.Length + i];
                UpdateWires();
                report($"已调整节点 {chapter.Rows[source][StoryField.ID]} 的画布位置。按住 Shift 拖动可排序。");
                return;
            }

            // Restore the highlight before the reorder callback redraws the graph.
            if (dropTarget >= 0) backgrounds[dropTarget].color = Default;
            int target = dropTarget;
            dropTarget = -1;
            if (target >= 0 && RectTransformUtility.RectangleContainsScreenPoint(Viewport, data.position, data.pressEventCamera))
                reorder(source, target, dropAfter);
            else
                report("请拖到目标节点上再松开以调整顺序。");
        }

        private void Update()
        {
            if (sortPointer == null || !RectTransformUtility.ScreenPointToLocalPointInRectangle(Viewport,
                sortPointer.position, sortPointer.pressEventCamera, out Vector2 point)) return;
            Rect area = Viewport.rect;
            if (!area.Contains(point)) return;
            const float margin = 54;
            Vector2 innerMin = area.min + Vector2.one * margin;
            Vector2 innerMax = area.max - Vector2.one * margin;
            Vector2 nearest = new Vector2(Mathf.Clamp(point.x, innerMin.x, innerMax.x), Mathf.Clamp(point.y, innerMin.y, innerMax.y));
            if (point == nearest) return;
            content.anchoredPosition -= (point - nearest) * (15 * Time.unscaledDeltaTime);
            Constrain();
            UpdateDropTarget(sortPointer);
        }

        private void OnDisable()
        {
            // The editor can be hidden while a drag is still in progress.
            sortPointer = null;
            if (dropTarget >= 0 && backgrounds[dropTarget] != null) backgrounds[dropTarget].color = Default;
            dropTarget = -1;
            if (draggedNode >= 0 && !sorting && wire != null && backgrounds[draggedNode] != null)
                MoveCard(draggedNode, dragStart);
            draggedNode = -1;
        }

        private bool TryGraphPoint(PointerEventData data, Vector2 position, out Vector2 point) =>
            RectTransformUtility.ScreenPointToLocalPointInRectangle(content, position, data.pressEventCamera, out point);

        private void UpdateDropTarget(PointerEventData data)
        {
            if (!TryGraphPoint(data, data.position, out Vector2 pointer)) return;
            int target = -1;
            for (int index = backgrounds.Length - 1; index >= 0; index--)
            {
                Vector2 delta = pointer - points[index];
                if (index == draggedNode || Mathf.Abs(delta.x) > CardWidth / 2 || Mathf.Abs(delta.y) > CardHeight / 2) continue;
                if (target < 0 || backgrounds[index].rectTransform.GetSiblingIndex() > backgrounds[target].rectTransform.GetSiblingIndex())
                    target = index;
            }
            bool after = target >= 0 && pointer.y < points[target].y;
            if (target == dropTarget && after == dropAfter) return;
            if (dropTarget >= 0) backgrounds[dropTarget].color = Default;
            dropTarget = target;
            dropAfter = after;
            if (target < 0)
            {
                report("拖到目标节点的上半部或下半部，放在它前面或后面。");
                return;
            }
            backgrounds[target].color = DropHighlight;
            string placement = after ? "后面" : "前面";
            report($"松开后移到节点 {chapter.Rows[target][StoryField.ID]} {placement}。");
        }

        private void MoveCard(int index, Vector2 position)
        {
            Vector2 delta = position - points[index];
            points[index] = position;
            backgrounds[index].rectTransform.anchoredPosition = position;
            foreach (var edge in edgeViews)
            {
                if (edge.Edge.Source != index || edge.Edge.Target >= 0) continue;
                points[edge.Target] += delta;
                portalCards[edge.Target - backgrounds.Length].anchoredPosition = points[edge.Target];
            }
            UpdateWires();
        }

        private void UpdateWires()
        {
            halfWidth = LaneStep / 2;
            top = 0;
            bottom = 0;
            foreach (Vector2 point in points)
            {
                halfWidth = Mathf.Max(halfWidth, Mathf.Abs(point.x) + LaneStep / 2);
                top = Mathf.Max(top, point.y + CardHeight / 2 + 45);
                bottom = Mathf.Min(bottom, point.y - CardHeight / 2 - 45);
            }
            int[] verticalOrder = Enumerable.Range(0, points.Length).OrderBy(index => points[index].y).ToArray();
            var blockedBends = new List<(float Low, float High)>();
            var sideLanes = new List<List<(float Low, float High)>>();
            float right = halfWidth;
            for (int i = 0; i < edgeViews.Count; i++)
            {
                var edge = edgeViews[i];
                Vector2 from = points[edge.Edge.Source] + new Vector2(edge.Offset, -CardHeight / 2);
                Vector2 to = points[edge.Target] + new Vector2(0, CardHeight / 2);
                bool side = !TryForwardBend(points, verticalOrder, edge.Edge.Source, edge.Target, from, to, blockedBends, out float bendY);
                float bendX = 0;
                if (side)
                {
                    int lane = ReserveSideLane(sideLanes, from.y, to.y);
                    bendX = halfWidth + 22 + lane * 14;
                    right = Mathf.Max(right, bendX);
                    bendY = (from.y + to.y) / 2;
                }
                strokes[i] = new StoryGraphLines.Stroke
                {
                    Start = from, End = to, Color = EdgeColor(edge.Edge.Type), BendX = bendX, BendY = bendY, SideRoute = side
                };
                if (edge.Label != null)
                    edge.Label.anchoredPosition = new Vector2(side ? bendX : (from.x + to.x) / 2, bendY);
            }
            float height = Mathf.Max(1, top - bottom);
            RectTransform rect = wire.rectTransform;
            rect.pivot = new Vector2(0.5f, -bottom / height);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2((right + 65) * 2, height);
            halfWidth = right;
            wire.Render(strokes);
        }

        internal static bool TryForwardBend(Vector2[] positions, int[] verticalOrder, int source, int target, Vector2 from, Vector2 to,
            List<(float Low, float High)> blocked, out float bendY)
        {
            bendY = 0;
            float lowest = to.y + 14;
            float highest = from.y - 14;
            if (lowest > highest) return false;

            const float horizontalPadding = CardWidth / 2 + 8;
            const float verticalPadding = CardHeight / 2 + 8;
            float left = Mathf.Min(from.x, to.x) - horizontalPadding;
            float right = Mathf.Max(from.x, to.x) + horizontalPadding;
            blocked.Clear();

            // Start with the cards whose bounds meet the vertical span of the connection.
            int first = 0;
            int last = verticalOrder.Length;
            while (first < last)
            {
                int middle = (first + last) / 2;
                if (positions[verticalOrder[middle]].y < to.y - verticalPadding) first = middle + 1;
                else last = middle;
            }
            for (int i = first; i < verticalOrder.Length; i++)
            {
                int card = verticalOrder[i];
                Vector2 point = positions[card];
                float low = point.y - verticalPadding;
                float high = point.y + verticalPadding;
                if (low > from.y) break;
                if (card == source || card == target || point.x < left || point.x > right) continue;
                if (Mathf.Abs(from.x - point.x) < horizontalPadding) lowest = Mathf.Max(lowest, high);
                if (Mathf.Abs(to.x - point.x) < horizontalPadding) highest = Mathf.Min(highest, low);
                if (lowest > highest) return false;
                blocked.Add((low, high));
            }

            float preferred = Mathf.Clamp(Mathf.Lerp(from.y, to.y, 0.48f), lowest, highest);
            float above = preferred;
            foreach (var band in blocked)
                if (above > band.Low && above < band.High) above = band.High;
            float below = preferred;
            for (int i = blocked.Count - 1; i >= 0; i--)
                if (below > blocked[i].Low && below < blocked[i].High) below = blocked[i].Low;
            if (above > highest && below < lowest) return false;
            bendY = below < lowest || (above <= highest && above - preferred <= preferred - below) ? above : below;
            return true;
        }

        internal static int ReserveSideLane(List<List<(float Low, float High)>> lanes, float fromY, float toY)
        {
            float low = Mathf.Min(fromY, toY) - 20;
            float high = Mathf.Max(fromY, toY) + 20;
            int index = 0;
            for (; index < lanes.Count; index++)
                if (!lanes[index].Any(span => low < span.High && high > span.Low)) break;
            if (index == lanes.Count) lanes.Add(new List<(float, float)>());
            lanes[index].Add((low, high));
            return index;
        }

        public void OnScroll(PointerEventData data)
        {
            if (points.Length == 0) return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(Viewport, data.position, data.enterEventCamera, out Vector2 pointer)) return;
            pointer.y -= Viewport.rect.yMax;
            SetZoom(zoom * Mathf.Pow(1.12f, data.scrollDelta.y), pointer);
        }

        private void SetZoom(float scale, Vector2 origin)
        {
            float next = Mathf.Clamp(scale, 0.26f, 1.8f);
            content.anchoredPosition = origin - (origin - content.anchoredPosition) * (next / zoom);
            zoom = next;
            content.localScale = new Vector3(zoom, zoom, 1);
            scaleText.text = $"{Mathf.RoundToInt(zoom * 100)}%";
            Constrain();
        }

        private void Constrain()
        {
            float x = Mathf.Max(70, halfWidth * zoom + Viewport.rect.width * 0.25f);
            float y = Mathf.Max(70, -bottom * zoom - Viewport.rect.height / 2);
            Vector2 position = content.anchoredPosition;
            content.anchoredPosition = new Vector2(Mathf.Clamp(position.x, -x, x), Mathf.Clamp(position.y, -100 - top * zoom, y));
        }

        internal static Vector2[] LayoutCards(StoryDocument document, IReadOnlyList<StoryFlow.Link> links, StoryFlow.Link[] portals)
        {
            int count = document.Rows.Count;
            var points = new Vector2[count + portals.Length];
            var levels = LayoutRows(count, links.ToLookup(edge => edge.Source));
            var incoming = links.Where(edge => edge.Target > edge.Source).ToLookup(edge => edge.Target, edge => edge.Source);
            var levelsWithPortals = new SortedDictionary<int, List<int>>();
            var pins = new List<Vector2>();
            for (int i = 0; i < points.Length; i++)
            {
                if (i < count && document.Rows[i].GraphPosition is { } pin)
                {
                    points[i] = new Vector2(pin.X, pin.Y);
                    pins.Add(points[i]);
                }
                int level = i < count ? levels[i] : levels[portals[i - count].Source] + 1;
                if (!levelsWithPortals.TryGetValue(level, out List<int> items))
                    levelsWithPortals.Add(level, items = new List<int>());
                items.Add(i);
            }
            pins.Sort((a, b) => b.y.CompareTo(a.y));

            foreach (var level in levelsWithPortals)
            {
                float baseline = -87 - level.Key * LevelStep;
                var items = level.Value.Select(node =>
                {
                    IEnumerable<int> parents = node < count ? incoming[node] : new[] { portals[node - count].Source };
                    Vector2[] predecessors = parents.Select(parent => points[parent]).ToArray();
                    return (Node: node, X: predecessors.Select(point => point.x).DefaultIfEmpty(0).Average(),
                        Y: Mathf.Min(baseline, predecessors.Select(point => point.y - LevelStep).DefaultIfEmpty(baseline).Min()),
                        Pinned: node < count && document.Rows[node].GraphPosition.HasValue);
                }).OrderBy(item => item.X).ToArray();
                float totalOffset = 0;
                float previousX = float.NegativeInfinity;
                foreach (var item in items)
                {
                    float x = Mathf.Max(item.X, previousX + LaneStep);
                    if (!item.Pinned) points[item.Node] = new Vector2(x, item.Y);
                    previousX = x;
                    totalOffset += x - item.X;
                }
                float offset = totalOffset / items.Length;
                foreach (var item in items)
                {
                    if (item.Pinned) continue;
                    Vector2 point = points[item.Node];
                    point.x -= offset;
                    // Manual placements stay fixed. Leave room for them when positioning automatic rows.
                    foreach (Vector2 pin in pins)
                        if (Mathf.Abs(pin.x - point.x) < CardWidth + 14 && Mathf.Abs(pin.y - point.y) < CardHeight + 14)
                            point.y = pin.y - LevelStep;
                    points[item.Node] = point;
                }
            }
            return points;
        }

        private static int[] LayoutRows(int count, ILookup<int, StoryFlow.Link> outgoing)
        {
            int[] levels = Enumerable.Repeat(-1, count).ToArray();
            int latest = -1;
            for (int i = 0; i < count; i++)
            {
                if (levels[i] < 0) levels[i] = latest + 1;
                latest = Mathf.Max(latest, levels[i]);
                foreach (StoryFlow.Link edge in outgoing[i])
                {
                    if (edge.Target > i)
                        levels[edge.Target] = Mathf.Max(levels[edge.Target], levels[i] + 1);
                }
            }
            return levels;
        }

        private Image Card(string title, string body, string detail, Vector2 position, Color tint, Action click)
        {
            RectTransform rect = MakeRect(content, title, position, new Vector2(CardWidth, CardHeight), new Vector2(0.5f, 0.5f));
            Image fill = Graphic(rect, Default, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.onClick.AddListener(() => click());
            RectTransform stripe = MakeRect(rect, "类型", new Vector2(-CardWidth / 2 + 2, 0), new Vector2(4, CardHeight), Vector2.one * 0.5f);
            stripe.anchorMin = stripe.anchorMax = Vector2.one * 0.5f;
            stripe.anchoredPosition = new Vector2(-CardWidth / 2 + 2, 0);
            Graphic(stripe, tint, false);
            GraphText(rect, title, new Vector2(4, 33), new Vector2(218, 28), 18, tint, false);
            GraphText(rect, body, new Vector2(4, 0), new Vector2(218, 43), 16, Ink, true);
            GraphText(rect, detail, new Vector2(4, -33), new Vector2(218, 26), 14, Muted, false);
            return fill;
        }

        private RectTransform AddEdgeLabel(StoryFlow.Link edge, string label, Color tint, bool clickable)
        {
            float width = Mathf.Clamp(label.Length * 16 + 20, 62, 216);
            RectTransform rect = MakeRect(content, "分支连线", Vector2.zero, new Vector2(width, 29), Vector2.one * 0.5f);
            Image image = Graphic(rect, new Color32(20, 32, 45, 255), clickable);
            TMP_Text caption = GraphText(rect, label, Vector2.zero, new Vector2(width - 8, 29), 15, tint, false);
            caption.alignment = TextAlignmentOptions.Center;
            if (clickable)
            {
                var button = rect.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => follow(edge, false));
            }
            return rect;
        }

        private TMP_Text GraphText(RectTransform parent, string text, Vector2 position, Vector2 size, int pointSize, Color tint, bool wrap)
        {
            RectTransform rect = MakeRect(parent, "文字", position, size, Vector2.one * 0.5f);
            rect.anchorMin = rect.anchorMax = Vector2.one * 0.5f;
            rect.anchoredPosition = position;
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.font = font;
            label.text = text ?? "";
            label.fontSize = pointSize;
            label.color = tint;
            label.raycastTarget = false;
            label.richText = false;
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableWordWrapping = wrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }

        private static RectTransform MakeRect(Transform parent, string name, Vector2 position, Vector2 size, Vector2 pivot)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1);
            rect.pivot = pivot;
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            return rect;
        }

        private static Image Graphic(RectTransform rect, Color tint, bool clickable)
        {
            var graphic = rect.gameObject.AddComponent<Image>();
            graphic.color = tint;
            graphic.raycastTarget = clickable;
            return graphic;
        }

        private static Color EdgeColor(StoryFlow.Kind type) => type == StoryFlow.Kind.Choice ? Branch :
            type == StoryFlow.Kind.Jump || type == StoryFlow.Kind.Condition ? Alternate : new Color32(104, 127, 157, 255);
    }
}
