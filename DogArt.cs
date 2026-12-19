using System.Windows;
using System.Windows.Media;

namespace DesktopDog;

/// <summary>Draws the dog from shapes, so it stays sharp at any size and needs no image files.</summary>
public static class DogArt
{
    static readonly Brush Fur = Paint("#EFA04B");
    static readonly Brush FurShade = Paint("#D1803A");
    static readonly Brush White = Paint("#FFF9F0");
    static readonly Brush WhiteShade = Paint("#E8DCCB");
    static readonly Brush Ink = Paint("#3B2A24");
    static readonly Brush Outline = Paint("#5B3A2B");
    static readonly Brush Pink = Paint("#F58A9B");
    static readonly Brush EarPink = Paint("#F7B9A6");
    static readonly Brush Blush = Paint("#66F58A7A");
    static readonly Brush Collar = Paint("#2F9FC4");
    static readonly Brush Tag = Paint("#FFD24A");

    static readonly Pen OutlinePen = Line(Outline, 4.4);
    static readonly Pen InkPen = Line(Ink, 2);
    static readonly Pen ThinInkPen = Line(Ink, 1.5);
    static readonly Pen CollarPen = Line(Collar, 5.5);
    static readonly Brush Red = Paint("#E0463E");
    static readonly Brush Purple = Paint("#7B5BD6");
    static readonly Pen RedCollarPen = Line(Red, 5.5);
    static readonly Pen DetailPen = Line(Outline, 2.2);
    static readonly Geometry PartyHat = Shape("M -8,0 L 3,-27 L 11,1 Q 2,5 -8,0 Z");
    static readonly Geometry HatStripe = Shape("M -5,-8 Q 2,-4 9,-7 M -1,-17 Q 3,-14.5 6.3,-16");
    static readonly Geometry Crown = Shape("M -11,1 L -13,-14 L -5,-7 L 1,-18 L 6,-7 L 14,-13 L 12,1 Q 1,5 -11,1 Z");
    static readonly Pen LegPen = Line(Fur, 12);
    static readonly Pen SockPen = Line(White, 12);
    static readonly Pen TailPen = Line(Fur, 11);
    static readonly Pen TailTipPenThin = Line(White, 2);
    static readonly Pen TailTipPen = Line(White, 9);
    static readonly Pen NeckPen = Line(Fur, 25);

    static readonly Geometry NearEar = Shape("M -17,-8 C -19,-22 -16,-34 -11,-40 C -3,-35 3,-26 4,-15 Z");
    static readonly Geometry NearEarInside = Shape("M -12,-13 C -13,-22 -12,-29 -10,-33 C -5,-29 -1,-23 0,-16 Z");
    static readonly Geometry FarEar = Shape("M 3,-14 C 4,-25 8,-33 14,-37 C 19,-30 19,-20 16,-10 Z");
    static readonly Geometry Heart = Shape("M 0,5 C -9,-1 -6,-8 -2.5,-7 C -1,-6.7 0,-5 0,-4 C 0,-5 1,-6.7 2.5,-7 C 6,-8 9,-1 0,5 Z");
    static readonly Geometry Drop = Shape("M 0,-6 C 2,-2 4,0 4,2.5 A 4,4 0 1 1 -4,2.5 C -4,0 -2,-2 0,-6 Z");
    static readonly Geometry Zed = Shape("M -3.5,-4 L 3.5,-4 L -3.5,4 L 3.5,4");

    static readonly Pen ZedHaloPen = Line(White, 5);
    static readonly Pen ZedPen = Line(Paint("#4B6FB5"), 2.2);
    static readonly Pen HaloPen = Line(White, 2.5);
    static readonly Brush BallFill = Paint("#D2EC3F");
    static readonly Pen SeamPen = Line(White, 1.7);
    static readonly Geometry BallSeams = Shape("M -6,-6 Q -0.5,0 -6,6 M 6,-6 Q 0.5,0 6,6");
    static readonly Brush HeartFill = Paint("#F0506E");
    static readonly Brush DropFill = Paint("#58B8EE");

    public static void Draw(DrawingContext dc, DogAnimator animator, Outfit outfit = Outfit.BlueCollar)
    {
        Draw(dc, animator.Pose, animator.Steps, outfit);
    }

    /// <summary>The dog facing us, seen for a moment while it turns. Look goes from -1 (left) to 1 (right).</summary>
    public static void DrawFront(DrawingContext dc, DogAnimator animator, double look, Outfit outfit)
    {
        var p = animator.Pose;
        double headX = look * 13, headY = p.HeadY;
        double top = Math.Min(headY + 12, -30), bottom = -9;
        var body = new EllipseGeometry(new Point(look * 3, (top + bottom) / 2), 22, (bottom - top) / 2 + 3);

        // The tail pokes out on the side it's leaving.
        var tail = Curve(new Point(-look * 8, -28), new Point(-look * 22 - 6, -34), new Point(-look * 26 - 4, -50));
        dc.DrawGeometry(null, Line(Outline, 15.4), tail);
        dc.DrawGeometry(null, TailPen, tail);

        dc.DrawGeometry(Outline, OutlinePen, body);
        Span<double> sides = [-11, 11];
        for (int i = 0; i < 2; i++)
            LegOutline(dc, new Point(sides[i] + look * 3, -20), new Point(sides[i] + look * 2 - 2, -6 + animator.Steps[i].Y));
        dc.DrawGeometry(Fur, null, body);
        dc.PushClip(body);
        dc.DrawEllipse(White, null, new Point(look * 6, top + 14), 13, 20);
        dc.Pop();
        for (int i = 0; i < 2; i++)
            LegFill(dc, new Point(sides[i] + look * 3, -20), new Point(sides[i] + look * 2 - 2, -6 + animator.Steps[i].Y), Fur, LegPen, SockPen, White);

        var neck = new Point(headX * 0.7, headY + 19);
        if (outfit == Outfit.Bandana)
        {
            var cloth = new StreamGeometry();
            using (var g = cloth.Open())
            {
                g.BeginFigure(neck + new Vector(-13, 0), true, true);
                g.LineTo(neck + new Vector(13, 0), true, true);
                g.LineTo(neck + new Vector(0, 18), true, true);
            }
            dc.DrawGeometry(Red, DetailPen, cloth);
            dc.DrawEllipse(White, null, neck + new Vector(-4, 5), 1.4, 1.4);
            dc.DrawEllipse(White, null, neck + new Vector(4, 5), 1.4, 1.4);
            dc.DrawEllipse(White, null, neck + new Vector(0, 11), 1.4, 1.4);
        }
        dc.DrawLine(outfit is Outfit.RedCollar or Outfit.Bandana ? RedCollarPen : CollarPen, neck + new Vector(-12, 0), neck + new Vector(12, 0));
        if (outfit != Outfit.Bandana) dc.DrawEllipse(Tag, ThinInkPen, neck + new Vector(0, 5), 4, 4);

        dc.PushTransform(new TranslateTransform(headX, headY));
        var skull = new EllipseGeometry(new Point(0, 0), 23, 18.5);
        for (int side = -1; side <= 1; side += 2)
        {
            dc.PushTransform(new ScaleTransform(side, 1));
            dc.PushTransform(new RotateTransform(-9, 0, 0)); // ears apart
            dc.PushTransform(new TranslateTransform(-3, 1));
            dc.DrawGeometry(Outline, OutlinePen, NearEar);
            dc.DrawGeometry(Fur, null, NearEar);
            dc.DrawGeometry(EarPink, null, NearEarInside);
            for (int i = 0; i < 3; i++) dc.Pop();
        }
        dc.DrawGeometry(Outline, OutlinePen, skull);
        dc.DrawGeometry(Fur, null, skull);
        double face = look * 7; // the face leads the turn
        dc.PushClip(skull);
        dc.DrawEllipse(White, null, new Point(face, -9), 4.5, 15);
        dc.DrawEllipse(White, null, new Point(face, 12), 17, 11);
        dc.Pop();
        for (int side = -1; side <= 1; side += 2)
        {
            dc.DrawEllipse(Blush, null, new Point(face + side * 14, 5), 4.5, 3);
            var eye = new Point(face + side * 10, -3);
            if (p.Eye > 0.2)
            {
                dc.DrawEllipse(Ink, null, eye, 3.6, 4.6 * Math.Min(1.2, p.Eye));
                dc.DrawEllipse(White, null, eye + new Vector(1.2, -1.7), 1.3, 1.4);
            }
            else dc.DrawGeometry(null, InkPen, Curve(eye + new Vector(-4, 0), eye + new Vector(0, p.Smile > 0.5 ? -5 : 4), eye + new Vector(4, 0)));
            dc.DrawGeometry(null, ThinInkPen, Curve(new Point(face, 8), new Point(face + side * 3, 12.5), new Point(face + side * 7, 9)));
        }
        if (p.Tongue > 0.05)
            dc.DrawGeometry(Pink, ThinInkPen, new RectangleGeometry(new Rect(face - 3.5, 10.5, 7, 3 + 6 * p.Tongue), 3.5, 3.5));
        dc.DrawEllipse(Ink, null, new Point(face, 4), 4.6, 3.4);
        dc.DrawEllipse(White, null, new Point(face + 1, 2.8), 1.4, 0.8);

        dc.PushTransform(new TranslateTransform(-1, -16));
        Hat(dc, outfit);
        dc.Pop();
        dc.Pop();
    }

    static void Hat(DrawingContext dc, Outfit outfit)
    {
        if (outfit == Outfit.PartyHat)
        {
            dc.DrawGeometry(Purple, DetailPen, PartyHat);
            dc.DrawGeometry(null, TailTipPenThin, HatStripe);
            dc.DrawEllipse(Tag, DetailPen, new Point(3, -27), 4, 4);
        }
        else if (outfit == Outfit.Crown)
        {
            dc.DrawGeometry(Tag, DetailPen, Crown);
            dc.DrawEllipse(Red, null, new Point(1, -4), 2.4, 2.4);
        }
    }

    static void Draw(DrawingContext dc, in Pose p, (double X, double Y)[] steps, Outfit outfit)
    {
        var body = new Matrix();
        body.Rotate(p.BodyRot);
        body.Translate(p.BodyX, p.BodyY);

        var hipFront = body.Transform(new Point(22, 7));
        var hipBack = body.Transform(new Point(-24, 7));
        Point Foot(double x, double y, int i, double offset) =>
            new(x + steps[i].X + offset, Math.Min(0, y + steps[i].Y) - 6);

        // Far legs.
        Leg(dc, hipFront + new Vector(5, 0), Foot(p.FrontX, p.FrontY, 2, 8), far: true);
        Leg(dc, hipBack + new Vector(5, 0), Foot(p.BackX, p.BackY, 3, 8), far: true);

        // Tail.
        var tailBase = body.Transform(new Point(-34, -6));
        double tail = (p.Tail + 180) * Math.PI / 180;
        var tailTip = tailBase + new Vector(Math.Cos(tail) * 25, Math.Sin(tail) * 25);
        var tailMid = tailBase + new Vector(Math.Cos(tail) * 13 - 3, Math.Sin(tail) * 13 + 3);
        var tailShape = Curve(tailBase, tailMid, tailTip);
        dc.DrawGeometry(null, Line(Outline, 15.4), tailShape);
        dc.DrawGeometry(null, TailPen, tailShape);
        dc.DrawLine(TailTipPen, tailTip + (tailMid - tailTip) * 0.25, tailTip);

        // Body, neck and near legs share one outline so no seams show between them.
        var bodyShape = new RectangleGeometry(new Rect(-39, -19, 78, 38), 25, 19, new MatrixTransform(body));
        var neckStart = body.Transform(new Point(22, -4));
        var head = new Point(p.HeadX, p.HeadY);
        var frontFoot = Foot(p.FrontX, p.FrontY, 0, 0);
        var backFoot = Foot(p.BackX, p.BackY, 1, 0);
        var haunch = new EllipseGeometry(new Point(p.BodyX - 13, -15), 18 * p.Haunch, 14.5 * p.Haunch);
        bool folded = p.Haunch > 0.05;

        dc.DrawLine(Line(Outline, 29.4), neckStart, head);
        dc.DrawGeometry(Outline, OutlinePen, bodyShape);
        LegOutline(dc, hipFront, frontFoot);
        LegOutline(dc, hipBack, backFoot);
        if (folded) dc.DrawGeometry(Outline, OutlinePen, haunch);

        dc.DrawLine(NeckPen, neckStart, head);
        dc.DrawGeometry(Fur, null, bodyShape);
        dc.PushClip(bodyShape);
        dc.PushTransform(new MatrixTransform(body));
        dc.DrawEllipse(White, null, new Point(8, 18), 40, 10);
        dc.DrawEllipse(White, null, new Point(38, 4), 17, 20);
        dc.DrawEllipse(White, null, new Point(-40, 5), 10, 13);
        dc.Pop();
        dc.Pop();
        LegFill(dc, hipBack, backFoot, Fur, LegPen, SockPen, White);
        LegFill(dc, hipFront, frontFoot, Fur, LegPen, SockPen, White);
        if (folded)
        {
            dc.DrawGeometry(Fur, null, haunch);
            // Just the top curve of the thigh, to separate it from the body.
            var thigh = new StreamGeometry();
            using (var g = thigh.Open())
            {
                g.BeginFigure(new Point(p.BodyX - 13 - 8 * p.Haunch, -15 - 13 * p.Haunch), false, false);
                g.ArcTo(new Point(p.BodyX - 13 + 17 * p.Haunch, -15 + 5 * p.Haunch),
                    new Size(18 * p.Haunch, 14.5 * p.Haunch), 0, false, SweepDirection.Clockwise, true, false);
            }
            dc.DrawGeometry(null, Line(FurShade, 2 * p.Haunch), thigh);
        }

        // Collar sits across the neck, just below the head.
        var along = head - neckStart;
        if (along.Length > 1)
        {
            along.Normalize();
            var across = new Vector(-along.Y, along.X);
            var middle = head - along * 23;
            if (outfit == Outfit.Bandana)
            {
                var corner = middle + across * 11 - along * 17;
                var cloth = new StreamGeometry();
                using (var g = cloth.Open())
                {
                    g.BeginFigure(middle - across * 11, true, true);
                    g.LineTo(middle + across * 13, true, true);
                    g.LineTo(corner, true, true);
                }
                dc.DrawGeometry(Red, DetailPen, cloth);
                foreach (var (a, b) in new[] { (2.0, 4.0), (8.0, 4.5), (8.5, 10.5) })
                    dc.DrawEllipse(White, null, middle + across * a - along * b, 1.4, 1.4);
            }
            bool red = outfit is Outfit.RedCollar or Outfit.Bandana;
            dc.DrawLine(red ? RedCollarPen : CollarPen, middle - across * 10.5, middle + across * 10.5);
            if (outfit != Outfit.Bandana) dc.DrawEllipse(Tag, ThinInkPen, middle + across * 8 - along * 5, 4, 4);
        }

        dc.PushTransform(new TranslateTransform(p.HeadX, p.HeadY));
        dc.PushTransform(new RotateTransform(p.HeadRot));
        Head(dc, p);
        dc.PushTransform(new TranslateTransform(1, -16));
        Hat(dc, outfit);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    static void Head(DrawingContext dc, in Pose p)
    {
        var skull = new EllipseGeometry(new Point(0, 0), 22, 18.5);
        var snout = new EllipseGeometry(new Point(18, 6), 13.5, 9.5);

        // The tongue hangs from behind the snout.
        if (p.Tongue > 0.05)
        {
            var tongue = new RectangleGeometry(new Rect(12.5, 9, 8, 5 + 11 * p.Tongue), 4, 4);
            dc.DrawGeometry(Pink, Line(Outline, 2.4), tongue);
        }

        var nearTurn = new RotateTransform(-50 * p.EarBack, -6, -12);
        var farTurn = new RotateTransform(-40 * p.EarBack, 9, -12);

        dc.PushTransform(farTurn);
        dc.DrawGeometry(Outline, OutlinePen, FarEar);
        dc.DrawGeometry(FurShade, null, FarEar);
        dc.Pop();
        dc.PushTransform(nearTurn);
        dc.DrawGeometry(Outline, OutlinePen, NearEar);
        dc.Pop();

        dc.DrawGeometry(Outline, OutlinePen, skull);
        dc.DrawGeometry(Outline, OutlinePen, snout);
        dc.DrawGeometry(Fur, null, skull);

        dc.PushClip(skull);
        dc.DrawEllipse(White, null, new Point(17, -10), 4.5, 15);   // blaze
        dc.DrawEllipse(White, null, new Point(9, 17), 19, 9);       // jaw
        dc.Pop();
        dc.DrawGeometry(White, null, snout);

        dc.PushTransform(nearTurn);
        dc.DrawGeometry(Fur, null, NearEar);
        dc.DrawGeometry(EarPink, null, NearEarInside);
        dc.Pop();

        dc.DrawEllipse(Blush, null, new Point(1, 6), 5, 3.2);

        var eye = new Point(8, -3);
        if (p.Eye > 0.2)
        {
            dc.DrawEllipse(Ink, null, eye, 3.6 * Math.Max(1, p.Eye), 4.6 * p.Eye);
            dc.DrawEllipse(White, null, eye + new Vector(1.2, -1.7 * p.Eye), 1.3, 1.4 * Math.Min(1, p.Eye));
        }
        else
        {
            // Closed eyes curve up when happy and down when asleep.
            double bend = p.Smile > 0.5 ? -5 : 4;
            dc.DrawGeometry(null, InkPen, Curve(eye + new Vector(-4, 0), eye + new Vector(0, bend), eye + new Vector(4, 0)));
        }

        dc.DrawGeometry(null, ThinInkPen, Curve(new Point(27, 6), new Point(25, 12), new Point(14, 10.5)));
        dc.DrawEllipse(Ink, null, new Point(28.5, 1.5), 4.6, 3.6);
        dc.DrawEllipse(White, null, new Point(29.5, 0.2), 1.4, 0.8);
    }

    static void Leg(DrawingContext dc, Point hip, Point foot, bool far)
    {
        LegOutline(dc, hip, foot);
        LegFill(dc, hip, foot, FurShade, Line(FurShade, 12), Line(WhiteShade, 12), WhiteShade);
    }

    static void LegOutline(DrawingContext dc, Point hip, Point foot)
    {
        dc.DrawLine(Line(Outline, 16.4), hip, foot);
        dc.DrawEllipse(Outline, OutlinePen, foot + new Vector(2.5, 1), 8, 5);
    }

    static void LegFill(DrawingContext dc, Point hip, Point foot, Brush fur, Pen leg, Pen sock, Brush paw)
    {
        dc.DrawLine(leg, hip, foot);
        var up = hip - foot;
        double length = Math.Max(up.Length, 1);
        dc.DrawLine(sock, foot + up * Math.Min(0.35, 5 / length), foot);
        dc.DrawEllipse(paw, null, foot + new Vector(2.5, 1), 8, 5);
    }

    public static void DrawBall(DrawingContext dc, Point at, double radius, double angle)
    {
        double size = radius / 10;
        dc.PushTransform(new TranslateTransform(at.X, at.Y));
        dc.PushTransform(new ScaleTransform(size, size));
        dc.DrawEllipse(Outline, null, default, 11, 11);
        dc.DrawEllipse(BallFill, null, default, 9, 9);
        dc.PushTransform(new RotateTransform(angle));
        dc.DrawGeometry(null, SeamPen, BallSeams);
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    public static void DrawEffect(DrawingContext dc, DogEffect kind, Point at, double size, double opacity)
    {
        dc.PushOpacity(opacity);
        dc.PushTransform(new TranslateTransform(at.X, at.Y));
        dc.PushTransform(new ScaleTransform(size, size));
        switch (kind)
        {
            case DogEffect.Heart:
                dc.DrawGeometry(HeartFill, HaloPen, Heart);
                dc.DrawGeometry(HeartFill, null, Heart);
                break;
            case DogEffect.Sweat:
                dc.DrawGeometry(DropFill, HaloPen, Drop);
                dc.DrawGeometry(DropFill, null, Drop);
                break;
            case DogEffect.Zed:
                dc.DrawGeometry(null, ZedHaloPen, Zed);
                dc.DrawGeometry(null, ZedPen, Zed);
                break;
        }
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    static StreamGeometry Curve(Point from, Point bend, Point to)
    {
        var curve = new StreamGeometry();
        using (var g = curve.Open())
        {
            g.BeginFigure(from, false, false);
            g.QuadraticBezierTo(bend, to, true, true);
        }
        curve.Freeze();
        return curve;
    }

    static Brush Paint(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    static Pen Line(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round,
        };
        pen.Freeze();
        return pen;
    }

    static Geometry Shape(string path)
    {
        var shape = Geometry.Parse(path);
        shape.Freeze();
        return shape;
    }
}

public enum DogEffect { Heart, Sweat, Zed }
