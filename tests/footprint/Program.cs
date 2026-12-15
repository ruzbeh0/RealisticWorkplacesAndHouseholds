using RealisticWorkplacesAndHouseholds;

internal static class Program
{
    private static int passed;
    private readonly record struct Point(float X, float Z);
    private static void Main()
    {
        Run("adjacent rings exclude the next polygon's sentinel", AdjacentRingSentinel);
        Run("final ring ends at buffer length without reading past it", FinalRing);
        Run("minimum triangle is valid", Triangle);
        Run("malformed ranges are rejected", InvalidRanges);
        Run("large range offsets cannot overflow validation", LargeRange);
        Run("ascending and descending edges cross the same ray", EdgeDirection);
        Run("very shallow edges retain signed nonzero denominators", ShallowEdges);
        Run("horizontal and duplicate edges do not cross", DegenerateEdges);
        Run("diamond winding and cyclic start are invariant", Diamond);
        Run("concave courtyard keeps notch outside for every winding", ConcaveCourtyard);
        Run("duplicate closing vertex preserves containment", ClosingVertex);
        Console.WriteLine($"PASS: {passed} footprint geometry regression cases.");
    }
    private static void Run(string name, Action test)
    { test(); passed++; Console.WriteLine("PASS " + name); }
    private static void Check(bool condition, string message)
    { if (!condition) throw new InvalidOperationException(message); }

    private static void AdjacentRingSentinel()
    {
        Point[] nodes = [new(0,0), new(10,0), new(10,10), new(0,10), new(100,100), new(101,100), new(101,101)];
        Check(FootprintGeometry.TryGetRingLength(0,4,nodes.Length,out int length), "First square range rejected");
        Check(length == 4, "End-exclusive square must contain four nodes");
        var ring = nodes.Skip(0).Take(length).ToArray();
        Check(!ring.Contains(nodes[4]), "Adjacent polygon's first node entered this ring");
        Check(Area(ring) == 100, "Square area contaminated by adjacent polygon");
    }
    private static void FinalRing()
    {
        Point[] nodes = [new(-1,-1), new(0,0), new(10,0), new(10,10), new(0,10)];
        Check(FootprintGeometry.TryGetRingLength(1,nodes.Length,nodes.Length,out int length), "Ring ending exactly at buffer length rejected");
        Check(length == 4 && Area(nodes.Skip(1).Take(length).ToArray()) == 100, "Final ring length/area incorrect");
    }
    private static void Triangle()
    { Check(FootprintGeometry.TryGetRingLength(2,5,5,out int length) && length == 3, "Three-node triangle rejected"); }
    private static void InvalidRanges()
    {
        foreach (var (start,end,count) in new[] { (-1,4,4),(0,5,4),(4,3,5),(0,0,4),(0,1,4),(0,2,4),(0,3,0),(0,3,-1),(5,8,7) })
            Check(!FootprintGeometry.TryGetRingLength(start,end,count,out _), $"Invalid range [{start},{end})/{count} accepted");
    }
    private static void LargeRange()
    {
        Check(FootprintGeometry.TryGetRingLength(int.MaxValue-3,int.MaxValue,int.MaxValue,out int length) && length == 3, "Valid large-offset triangle rejected");
        Check(!FootprintGeometry.TryGetRingLength(int.MinValue,int.MaxValue,int.MaxValue,out _), "Overflowing span accepted");
    }
    private static void EdgeDirection()
    {
        foreach (var (start,end) in new[] { (new Point(0,0),new Point(10,10)), (new Point(10,0),new Point(10,10)) })
        {
            Check(Cross(new(1,5),start,end) && Cross(new(1,5),end,start), "Intersection changed when edge direction reversed");
            Check(!Cross(new(15,5),start,end) && !Cross(new(15,5),end,start), "Ray to the right should miss the edge");
        }
    }
    private static void ShallowEdges()
    {
        var a = new Point(0,0); var b = new Point(10,0.00000001f); var insideRay = new Point(1,0.000000005f);
        Check(Cross(insideRay,a,b) && Cross(insideRay,b,a), "Near-horizontal edge lost its signed crossing");
        Check(!Cross(new(8,0.000000005f),a,b), "Crossing should remain left of this point");
    }
    private static void DegenerateEdges()
    {
        Check(!Cross(new(1,5),new(0,5),new(10,5)), "Horizontal edge crossed");
        Check(!Cross(new(1,5),new(10,5),new(10,5)), "Duplicate vertex crossed");
    }
    private static void Diamond()
    {
        Point[] polygon = [new(0,5),new(5,0),new(10,5),new(5,10)];
        for (float x=0.25f; x<10; x+=0.5f)
            for (float z=0.125f; z<10; z+=0.5f)
                CheckAllOrders(polygon,new(x,z),Math.Abs(x-5)+Math.Abs(z-5)<5);
    }
    private static void ConcaveCourtyard()
    {
        Point[] polygon = [new(0,0),new(10,0),new(10,10),new(7,10),new(7,3),new(3,3),new(3,10),new(0,10)];
        foreach (var (point,expected) in new[] { (new Point(1,8),true),(new Point(9,8),true),(new Point(5,1),true),
            (new Point(5,5),false),(new Point(5,11),false),(new Point(-1,5),false) })
            CheckAllOrders(polygon,point,expected);
    }
    private static void ClosingVertex()
    {
        Point[] polygon = [new(0,5),new(5,0),new(10,5),new(5,10),new(0,5)];
        CheckAllOrders(polygon,new(5,5),true); CheckAllOrders(polygon,new(9,9),false);
    }
    private static void CheckAllOrders(Point[] polygon,Point point,bool expected)
    {
        for(int shift=0;shift<polygon.Length;shift++)
        {
            var order=polygon.Skip(shift).Concat(polygon.Take(shift)).ToArray();
            Check(Inside(order,point)==expected,$"Forward polygon mismatch at ({point.X},{point.Z}), shift {shift}");
            Check(Inside(order.Reverse().ToArray(),point)==expected,$"Reversed polygon mismatch at ({point.X},{point.Z}), shift {shift}");
        }
    }
    private static bool Cross(Point point,Point start,Point end) => FootprintGeometry.CrossesRay(point.X,point.Z,start.X,start.Z,end.X,end.Z);
    private static bool Inside(Point[] ring,Point point)
    {
        bool inside=false;
        for(int i=0,j=ring.Length-1;i<ring.Length;j=i++) if(Cross(point,ring[i],ring[j])) inside=!inside;
        return inside;
    }
    private static double Area(Point[] ring)
    {
        double sum=0;
        for(int i=0,j=ring.Length-1;i<ring.Length;j=i++) sum+=(double)ring[j].X*ring[i].Z-(double)ring[i].X*ring[j].Z;
        return Math.Abs(sum)*0.5;
    }
}
