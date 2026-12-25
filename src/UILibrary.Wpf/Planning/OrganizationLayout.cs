using System.Windows;

namespace UILibrary.Wpf.Planning;

/// <summary>Puts each box above the middle of the boxes below it, with branches as close to each other as their outlines allow.</summary>
internal static class OrganizationLayout
{
    private const double Beside = 20, Below = 44, Grain = 8, Indent = 16, StackGap = 10;

    private sealed class Node(OrganizationBox box, Size size, int level)
    {
        public OrganizationBox Box { get; } = box;
        public Size Size { get; } = size;
        public int Level { get; } = level;
        public System.Windows.Media.FormattedText? Text, Detail;
        public List<Node> Items { get; } = [];
        public bool IsStack;
        /// <summary>From the middle of the box above.</summary>
        public double X;
        /// <summary>The outline of the branch, from its own middle, one number for each step down the chart.</summary>
        public double[] Left = [], Right = [];
    }

    /// <param name="stacksLast">Boxes with none below them stand in a column under the box above, when all of its boxes are like that.</param>
    public static BoxLayout Make(IReadOnlyList<OrganizationBox> roots, bool stacksLast, PlanInk ink)
    {
        var layout = new BoxLayout();
        if (roots.Count == 0) return layout;
        var heights = new List<double>();
        var nodes = roots.Select(r => Read(r, 0)).ToList();
        var tops = new List<double> { 0 };
        foreach (var height in heights) tops.Add(tops[^1] + height + Below);
        foreach (var node in nodes) Arrange(node);
        Join(nodes);
        foreach (var node in nodes) Put(node, node.X, tops[0]);
        return layout.Close();

        Node Read(OrganizationBox box, int level)
        {
            var (text, detail, size) = BoxLayout.Measure(ink, box);
            var node = new Node(box, new Size(Math.Ceiling(Math.Max(size.Width + 2 * BoxLayout.Pad + 4, 120) / 2) * 2, Math.Ceiling(size.Height + 16)), level) { Text = text, Detail = detail };
            if (heights.Count == level) heights.Add(0);
            heights[level] = Math.Max(heights[level], node.Size.Height);
            if (!box.IsExpanded) return node;
            foreach (var item in box.Items) node.Items.Add(Read(item, level + 1));
            node.IsStack = stacksLast && node.Items.Count > 1 && box.Items.All(i => i.Items.Count == 0);
            return node;
        }

        void Arrange(Node node)
        {
            foreach (var item in node.Items) Arrange(item);
            var (top, half) = (tops[node.Level], node.Size.Width / 2);
            if (node.IsStack)
            {
                var bottom = tops[node.Level + 1] + node.Items.Sum(i => i.Size.Height + StackGap);
                (node.Left, node.Right) = Outline(top, bottom, -half, half);
                Widen(node, tops[node.Level + 1], bottom, -4, Indent + node.Items.Max(i => i.Size.Width));
                foreach (var item in node.Items) item.X = Indent + item.Size.Width / 2;
                return;
            }
            if (node.Items.Count > 0)
            {
                Join(node.Items);
                var middle = (node.Items[0].X + node.Items[^1].X) / 2;
                foreach (var item in node.Items) item.X -= middle;
            }
            (node.Left, node.Right) = Outline(top, top + node.Size.Height + Below / 2, -half, half);
            var count = node.Items.Select(i => i.Left.Length).Append(node.Left.Length).Max();
            var (own, before) = (node.Left.Length, (node.Left, node.Right));
            (node.Left, node.Right) = (new double[count], new double[count]);
            for (var i = 0; i < count; i++)
            {
                (node.Left[i], node.Right[i]) = i < own ? (before.Left[i], before.Right[i]) : (double.PositiveInfinity, double.NegativeInfinity);
                foreach (var item in node.Items)
                    if (i < item.Left.Length) (node.Left[i], node.Right[i]) = (Math.Min(node.Left[i], item.X + item.Left[i]), Math.Max(node.Right[i], item.X + item.Right[i]));
            }
        }

        // Next to each other, each as far left as it fits.
        void Join(List<Node> items)
        {
            var edge = new List<double>();
            foreach (var item in items)
            {
                double x = 0;
                for (var i = 0; i < Math.Min(edge.Count, item.Left.Length); i++)
                    if (double.IsFinite(edge[i]) && double.IsFinite(item.Left[i])) x = Math.Max(x, edge[i] - item.Left[i] + Beside);
                item.X = x;
                for (var i = 0; i < item.Right.Length; i++)
                {
                    if (i == edge.Count) edge.Add(double.NegativeInfinity);
                    edge[i] = Math.Max(edge[i], x + item.Right[i]);
                }
            }
        }

        void Put(Node node, double x, double y)
        {
            x = Math.Round(x);
            var place = new Rect(x - node.Size.Width / 2, y, node.Size.Width, node.Size.Height);
            layout.Boxes.Add(new(node.Box, place, node.Text!, node.Detail));
            var next = tops[node.Level + 1];
            foreach (var item in node.Items)
            {
                // A row is as high as its highest box, and the line to it leaves from there.
                var at = Math.Round(x + item.X);
                Point[] points = node.IsStack
                    ? [new(x, place.Bottom), new(x, next + item.Size.Height / 2), new(at - item.Size.Width / 2, next + item.Size.Height / 2)]
                    : [new(x, place.Bottom), new(x, next - Below / 2 + 8), new(at, next - Below / 2 + 8), new(at, next)];
                if (!node.IsStack && Math.Abs(at - x) < 0.5) points = [points[0], points[^1]];
                layout.Lines.Add(new(node.Box, item.Box, points, false));
                Put(item, at, next);
                if (node.IsStack) next += item.Size.Height + StackGap;
            }
        }
    }

    private static (double[], double[]) Outline(double top, double bottom, double left, double right)
    {
        var (lefts, rights) = (new double[(int)Math.Ceiling(bottom / Grain)], new double[(int)Math.Ceiling(bottom / Grain)]);
        for (var i = 0; i < lefts.Length; i++)
            (lefts[i], rights[i]) = i >= (int)(top / Grain) ? (left, right) : (double.PositiveInfinity, double.NegativeInfinity);
        return (lefts, rights);
    }

    private static void Widen(Node node, double top, double bottom, double left, double right)
    {
        for (var i = (int)(top / Grain); i < Math.Min((int)Math.Ceiling(bottom / Grain), node.Left.Length); i++) (node.Left[i], node.Right[i]) = (left, right);
    }
}
