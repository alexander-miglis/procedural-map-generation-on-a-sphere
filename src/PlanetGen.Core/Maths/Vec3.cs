namespace PlanetGen.Core.Maths;

/// <summary>A double-precision 3D vector. Points on the planet are unit vectors.</summary>
public readonly struct Vec3 : IEquatable<Vec3>
{
    public readonly double X;
    public readonly double Y;
    public readonly double Z;

    public Vec3(double x, double y, double z) { X = x; Y = y; Z = z; }

    public static readonly Vec3 Zero = new(0, 0, 0);
    public static readonly Vec3 UnitX = new(1, 0, 0);
    public static readonly Vec3 UnitY = new(0, 1, 0);
    public static readonly Vec3 UnitZ = new(0, 0, 1);

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator -(Vec3 a) => new(-a.X, -a.Y, -a.Z);
    public static Vec3 operator *(Vec3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator *(double s, Vec3 a) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator /(Vec3 a, double s) => new(a.X / s, a.Y / s, a.Z / s);

    public double Dot(Vec3 b) => X * b.X + Y * b.Y + Z * b.Z;

    public Vec3 Cross(Vec3 b) => new(
        Y * b.Z - Z * b.Y,
        Z * b.X - X * b.Z,
        X * b.Y - Y * b.X);

    public double LengthSquared => X * X + Y * Y + Z * Z;
    public double Length => Math.Sqrt(LengthSquared);

    public Vec3 Normalized()
    {
        double len = Length;
        return len > 1e-300 ? new Vec3(X / len, Y / len, Z / len) : UnitZ;
    }

    /// <summary>Component of this vector perpendicular to <paramref name="normal"/> (which must be unit length).</summary>
    public Vec3 TangentTo(Vec3 normal) => this - normal * Dot(normal);

    public static Vec3 Lerp(Vec3 a, Vec3 b, double t) => a + (b - a) * t;

    /// <summary>Latitude in radians, -pi/2 (south) .. +pi/2 (north). Assumes a unit vector.</summary>
    public double Latitude => Math.Asin(Math.Clamp(Z, -1.0, 1.0));

    /// <summary>Longitude in radians, -pi .. +pi.</summary>
    public double Longitude => Math.Atan2(Y, X);

    public static Vec3 FromLatLon(double latRadians, double lonRadians)
    {
        double c = Math.Cos(latRadians);
        return new Vec3(c * Math.Cos(lonRadians), c * Math.Sin(lonRadians), Math.Sin(latRadians));
    }

    /// <summary>Rotate around a unit <paramref name="axis"/> by <paramref name="angle"/> radians (Rodrigues' formula).</summary>
    public Vec3 RotatedAround(Vec3 axis, double angle)
    {
        double c = Math.Cos(angle), s = Math.Sin(angle);
        return this * c + axis.Cross(this) * s + axis * (axis.Dot(this) * (1 - c));
    }

    /// <summary>
    /// Builds the local east/north tangent frame at <paramref name="p"/> for a planet spinning about +Z.
    /// Degenerates gracefully at the poles.
    /// </summary>
    public static void TangentFrame(Vec3 p, out Vec3 east, out Vec3 north)
    {
        // Closed form for a unit p. east = normalize(Z x p) = (-y, x, 0) / h, and the cross
        // product p x east then comes out already unit length, so one square root does the whole
        // frame -- no cross products and no normalise calls. This runs per region per frame.
        double h2 = p.X * p.X + p.Y * p.Y;
        if (h2 < 1e-12)
        {
            // At a pole east is undefined. These are the values the cross-product form produced,
            // kept identical so a camera pointed straight at a pole is unaffected.
            east = new Vec3(0, p.Z >= 0 ? -1 : 1, 0);
            north = UnitX;
            return;
        }

        double h = Math.Sqrt(h2);
        double inv = 1.0 / h;
        east = new Vec3(-p.Y * inv, p.X * inv, 0);
        north = new Vec3(-p.Z * p.X * inv, -p.Z * p.Y * inv, h);
    }

    public bool Equals(Vec3 other) => X == other.X && Y == other.Y && Z == other.Z;
    public override bool Equals(object? obj) => obj is Vec3 v && Equals(v);
    public override int GetHashCode() => HashCode.Combine(X, Y, Z);
    public override string ToString() => $"({X:0.####}, {Y:0.####}, {Z:0.####})";
}
