using PlanetGen.Core.Generation;
using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using PlanetGen.Rendering.Caves;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>The part of the surface view that has to do with caves.</summary>
public sealed partial class GlSurfaceRenderer
{
    private CaveScene? _caves;
    private GlProgram? _caveRock, _caveWater, _caveShadow;
    private Action? _pumpCaves;

    /// <summary>Caves near the camera and what is known of the rest, or null before the first frame.</summary>
    public CaveScene? Caves => _caves;

    /// <summary>The first shaders of a cave are made when the first cave comes near: most flights never see one.</summary>
    private void MakeCavePrograms()
    {
        if (_caveRock != null) return;
        string vertex = Version + FrameGlsl + NoiseGlsl + PyramidGlsl + CaveGlsl.VertexMain;
        _caveRock = new GlProgram(_gl, BuildProgram(_gl, vertex,
            Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + SunShadows.Glsl + GroundGlsl.Maps + GroundGlsl.Cover
            + RockMaterial.Kinds + RockMaterial.Glsl + CaveGlsl.FragmentMain));
        _caveWater = new GlProgram(_gl, BuildProgram(_gl, vertex,
            Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + OceanGlsl + RockMaterial.Kinds + CaveGlsl.WaterMain));
        _caveShadow = new GlProgram(_gl, BuildProgram(_gl, vertex, Version + "\nvoid main() { }\n"));
    }

    /// <summary>
    /// Before anything is placed about the camera: lets it into a cave, and keeps it out of the walls there.
    /// </summary>
    private void PassCaves(Planet planet, RenderOptions options)
    {
        _caves ??= new CaveScene(_gl);
        if (options.ShowCaves) _caves.Pass(planet, options, WaitForGround && _pumpCaves != null, () => _pumpCaves!.Invoke());
        else _caves.Leave();
    }

    /// <summary>
    /// Has the ground looked at where caves might be. It borrows the pyramid's program, which by now has
    /// everything set that does not depend on the place, and gives it another place.
    /// </summary>
    private void SurveyCaves(Planet planet, RenderOptions options, double detailFrequency, double unit)
    {
        if (!options.ShowCaves) return;
        void Place(uint program, Vec3 at)
        {
            int L(string n) => _gl.GetUniformLocation(program, n);
            BindTerrainTextures(L);
            Vec3.TangentFrame(at, out Vec3 east, out Vec3 north);
            ContinuousTerrain.ComputeAnchors(at, detailFrequency, planet.Options.Seed, out float[] cell, out float[] frac, out float[] warpCell, out float[] warpFrac);
            Landforms.ComputeAnchors(at, planet.Options.Seed, out float[] macroCell, out float[] macroFrac);
            Landforms.ComputeDuneAnchors(at, planet.Options.Seed, out float[] duneCell, out float[] duneFrac);
            _gl.Uniform3(L("camPos"), (float)at.X, (float)at.Y, (float)at.Z);
            _gl.Uniform3(L("camLow"), LandmarkField.Split(at.X).Low, LandmarkField.Split(at.Y).Low, LandmarkField.Split(at.Z).Low);
            _gl.Uniform3(L("east"), (float)east.X, (float)east.Y, (float)east.Z);
            _gl.Uniform3(L("north"), (float)north.X, (float)north.Y, (float)north.Z);
            _gl.Uniform3(L("anchorCell"), (uint)MaxOctaves, cell.AsSpan());
            _gl.Uniform3(L("anchorFrac"), (uint)MaxOctaves, frac.AsSpan());
            _gl.Uniform3(L("warpCell"), warpCell[0], warpCell[1], warpCell[2]);
            _gl.Uniform3(L("warpFrac"), warpFrac[0], warpFrac[1], warpFrac[2]);
            _gl.Uniform3(L("macroCell"), (uint)Landforms.MacroCount, macroCell.AsSpan());
            _gl.Uniform3(L("macroFrac"), (uint)Landforms.MacroCount, macroFrac.AsSpan());
            _gl.Uniform3(L("duneCell"), (uint)Landforms.Dunes.Length, duneCell.AsSpan());
            _gl.Uniform3(L("duneFrac"), (uint)Landforms.Dunes.Length, duneFrac.AsSpan());
        }
        _caves!.Pump(_pyramid!.Program, _skyVao, detailFrequency, unit, Place, 1, false);
        // For a frame that must be complete, the same again and again from inside Pass.
        _pumpCaves = () => _caves.Pump(_pyramid.Program, _skyVao, detailFrequency, unit, Place, 4, true);
    }

    private void CaveMouths(GlProgram p, Vec3 east, Vec3 north, Vec3 position)
    {
        if (_caves == null) return;
        p.SetFloat("uCaveOver", double.IsNaN(_caves.EyeLevel) ? 0f : (float)(_caves.EyeLevel / PlanetRadiusMeters));
        if (p.L("uCaveCount") >= 0) _caves.Mouths(p.L, _pyramid!.Anchor, east, north);
    }

    /// <summary>The rock of the caves, in the frame or in a shadow map.</summary>
    private void DrawCaves(Action<GlProgram> shared, Vec3 position, RenderOptions options, float[] matrix, double detailFrequency, double pixAng, bool shadow)
    {
        if (_caves is not { Visible: true }) return;
        MakeCavePrograms();
        GlProgram p = shadow ? _caveShadow! : _caveRock!;
        p.Use();
        shared(p);
        if (!shadow)
        {
            p.SetInt("uMatOct", Landforms.OctaveForCell(detailFrequency, 420));
            p.SetInt("uMacroLevel", HeightPyramid.LevelForSpacing(128.0 / PlanetRadiusMeters));
            p.SetFloat("uPixelAngle", (float)pixAng);
            _shadows!.Bind(p.L, 24);
            BindRock(p, position, options);
        }
        _gl.UniformMatrix4(p.L("uViewProj"), 1, false, matrix.AsSpan());
        // The fragments write their own depth, so nothing hidden is skipped by the card. The far sides of the rock at least need no shading.
        if (!shadow) { _gl.Enable(EnableCap.CullFace); _gl.CullFace(TriangleFace.Back); }
        _caves.Draw(p.L, false, shadow);
        _gl.Disable(EnableCap.CullFace);
    }

    private void DrawCaveWater(Action<GlProgram> shared, float[] matrix, double detailFrequency, double pixAng)
    {
        if (_caves is not { Visible: true }) return;
        MakeCavePrograms();
        GlProgram p = _caveWater!;
        p.Use();
        shared(p);
        p.SetInt("uMatOct", Landforms.OctaveForCell(detailFrequency, 420));
        p.SetFloat("uPixelAngle", (float)pixAng);
        _gl.UniformMatrix4(p.L("uViewProj"), 1, false, matrix.AsSpan());
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.DepthMask(false);
        _caves.Draw(p.L, true);
        _gl.DepthMask(true);
        _gl.Disable(EnableCap.Blend);
    }
}
