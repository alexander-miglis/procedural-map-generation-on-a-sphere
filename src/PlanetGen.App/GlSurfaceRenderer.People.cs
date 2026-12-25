using System.Globalization;
using PlanetGen.Core.Landscape;
using PlanetGen.Core.Maths;
using PlanetGen.Core.Society;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Medieval;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>The people one can walk up to, and a parade of them to look at.</summary>
public sealed partial class GlSurfaceRenderer
{
    private PersonRenderer? _people;
    private GlProgram? _peopleProgram, _peopleShadow;

    /// <summary>Before anything asks for people. Nothing is made while there is nobody to draw.</summary>
    private PersonRenderer PeopleBegin(Vec3 position, double eyeLevel, Vec3 forward, Vec3 right, Vec3 up, double tanHalf, double aspect, double pixelAngle)
    {
        _people ??= new PersonRenderer(_gl);
        _people.Wait = WaitForGround;
        _people.Begin(position * (Geo.Radius + eyeLevel), forward, right, up, tanHalf, aspect, pixelAngle);
        return _people;
    }

    private void MakePeoplePrograms()
    {
        if (_peopleProgram is not null) return;
        string stage = Version + NatureRenderer.Defines(_gl) + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + SunShadows.Glsl;
        _peopleProgram = new GlProgram(_gl, BuildProgram(_gl, stage + PersonGlsl.Vertex, stage + PersonGlsl.Fragment));
        _peopleShadow = new GlProgram(_gl, BuildProgram(_gl, stage + PersonGlsl.Vertex, stage + PersonGlsl.ShadowFragment));
    }

    /// <summary>In the light, or, with <paramref name="shadow"/>, into a map of the sun's.</summary>
    private void DrawPeople(Action<GlProgram> shared, float[] matrix, bool shadow)
    {
        if (_people is not { Drawn: > 0 }) return;
        MakePeoplePrograms();
        GlProgram p = shadow ? _peopleShadow! : _peopleProgram!;
        p.Use();
        shared(p);
        if (shadow) p.SetFloat("uTurn", 0f);
        _gl.UniformMatrix4(p.L("uViewProj"), 1, false, matrix.AsSpan());
        p.SetFloat("uForShadow", shadow ? 1 : 0);
        if (!shadow)
        {
            _shadows!.Bind(p.L, 24);
            _kit?.BindMaterials(p.L, 22);
            NatureRenderer.DepthPerVertex(_gl, true);
        }
        _people.Draw(p.L, PeopleUnit, shadow);
        if (!shadow) NatureRenderer.DepthPerVertex(_gl, false);
    }

    /// <summary>Texture units of our own; everybody else's end at 38.</summary>
    private const int PeopleUnit = 40;

    private void DisposePeople()
    {
        _people?.Dispose();
        _peopleProgram?.Dispose();
        _peopleShadow?.Dispose();
    }

    // ---------------------------------------------------------------- the parade

    private string? _parade;
    private Vec3 _paradeAt, _paradeAhead;

    /// <summary>
    /// For looking at people without having to go and find them: PLANETGEN_PARADE lines them up in front of the camera.
    /// "all" is every role, men in front of women; "crowd" sixty of them; "doings" somebody at everything there is to do;
    /// the name of a role seven of that.
    /// "children" is one at each of their games, by age from the left.
    /// Then, in any order: "@4" metres away, "~30" turned by degrees, "+Walk" doing that, "#7" others of the same, "%8" years old.
    /// </summary>
    private void Parade(PersonRenderer people, Vec3 position, Vec3 forwardFlat, double groundLevel, double seconds)
    {
        string? wanted = Environment.GetEnvironmentVariable("PLANETGEN_PARADE");
        if (string.IsNullOrEmpty(wanted)) { _parade = null; return; }
        if (wanted != _parade) (_parade, _paradeAt, _paradeAhead) = (wanted, position, forwardFlat);

        string what = "all";
        double metres = 4, turned = 0;
        int seed = 0, count = 7, years = 0;
        Doing doing = Doing.Stand;
        foreach (string s in wanted.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            switch (s[0])
            {
                case '@': double.TryParse(s.AsSpan(1), CultureInfo.InvariantCulture, out metres); break;
                case '~': double.TryParse(s.AsSpan(1), CultureInfo.InvariantCulture, out turned); break;
                case '#': int.TryParse(s.AsSpan(1), out seed); break;
                case '*': int.TryParse(s.AsSpan(1), out count); break;
                case '%': int.TryParse(s.AsSpan(1), out years); break;
                case '+': Enum.TryParse(s.AsSpan(1), true, out doing); break;
                default: what = s; break;
            }
        Vec3.TangentFrame(_paradeAt, out Vec3 east, out Vec3 north);
        double ahead = Math.Atan2(_paradeAhead.Dot(east), _paradeAhead.Dot(north));
        Vec3 aside = _paradeAhead.Cross(_paradeAt).Normalized();
        var realm = RealmColours.FromSeed(seed);

        void Put(int n, Role role, bool woman, double across, double away, double facing)
        {
            if (what == "doings") doing = (Doing)n;
            long who = 1000 + seed * 1009L + n;
            double pace = doing == Doing.Run ? 3.1 : 1.25, moved = doing == Doing.Fall ? 0.55 : Geo.Hash(who, 5) * 9 + seconds * (doing is Doing.Walk or Doing.Run or Doing.March or Doing.Carry or Doing.Ring or Doing.Hoop or Doing.Gallop or Doing.Fetch or Doing.Gather or Doing.Drive ? pace : 1);
            Vec3 at = (_paradeAt + aside * (across / Geo.Radius) + _paradeAhead * (away / Geo.Radius)).Normalized();
            int age = years > 0 ? years : role switch { Role.Child when what is "children" => 5 + n % 9, Role.Child => 6 + (int)(Geo.Hash(who, 6) * 8), Role.Elder => 66 + (int)(Geo.Hash(who, 6) * 15), _ => 18 + (int)(Geo.Hash(who, 6) * 45) };
            var figure = new Figure(who, role, woman, (int)(who * 7 & 1023), 0, at, ahead + Math.PI + facing * Math.PI / 180, doing, moved) { Age = age };
            people.Add(figure, groundLevel, realm, age, seconds);
        }

        if (what == "crowd")
        {
            for (int i = 0; i < 60; i++)
            {
                double a = Geo.Hash(seed, i, 1), b = Geo.Hash(seed, i, 2);
                Put(i, (Role)(int)(Geo.Hash(seed, i, 3) * 21), Geo.Hash(seed, i, 4) < 0.5, (i % 10 - 4.5 + a * 0.7) * 1.3, metres + (i / 10 + b * 0.7) * 1.6, turned + 360 * Geo.Hash(seed, i, 5));
            }
        }
        else if (what == "doings")
        {
            int all = Enum.GetValues<Doing>().Length;
            for (int i = 0; i < all; i++)
                Put(i, (Doing)i switch { Doing.Beg => Role.Beggar, Doing.Guard or Doing.March or Doing.Fight => Role.Guard, Doing.Shoot => Role.Archer, Doing.Kneel => Role.Priest, _ => (Role)(i * 5 % 7) }, i % 2 == 1, (i % 8 - 3.5) * 1.5, metres + i / 8 * 2.2, turned);
        }
        else if (what == "children")
        {
            for (int i = 0; i < 24; i++)
            {
                doing = i < 9 ? Doing.Stand : (Doing)((int)Doing.Ring + i - 9);
                Put(i, Role.Child, i % 2 == 1, (i % 9 - 4) * 0.75, metres + i / 9 * 1.5, turned);
            }
        }
        else if (Enum.TryParse(what, true, out Role role))
        {
            for (int i = 0; i < count; i++) Put(i, role, i % 2 == 1, (i - (count - 1) / 2.0) * 0.85, metres, turned);
        }
        else
        {
            const int roles = (int)Role.Drummer + 1;
            for (int i = 0; i < roles * 2; i++)
                Put(i, (Role)(i % roles), i >= roles, (i % 14 - 6.5) * 0.95, metres + i / 14 * 1.7, turned);
        }
    }
}
