using PlanetGen.Core.Maths;
using PlanetGen.Rendering;
using Silk.NET.OpenGL;

namespace PlanetGen.App;

/// <summary>
/// The weather's part of a frame. Before anything is shaded: how much sun the clouds let through to the
/// ground, and a picture of the sky for water to mirror. After everything is drawn: lightning, the
/// clouds themselves, and the rain or snow that falls before the eye.
/// </summary>
public sealed partial class GlSurfaceRenderer
{
    private const int NoiseUnit = 32, WeatherUnit = 33, DomeUnit = 34, ShadeUnit = 35, CloudUnit = 36, PlaceUnit = 37, ShelterUnit = 38;
    private const int NoiseRes = 128, DomeRes = 256, ShadeRes = 512;
    /// <summary>Clouds are soft: beyond so many pixels across, more of them show nothing new.</summary>
    private static int CloudsAcross(RenderQuality quality) => quality switch { RenderQuality.Fast => 720, RenderQuality.Balanced => 1000, _ => 1400 };

    private static readonly double[] CloudTiles = { 7300, 1310, 61000, 610000, 2900000, 47000, 13000 };   // TILE and WIDE in WeatherGlsl
    private static readonly int[] CloudTurns = { 2, 0, 1, 2, 3, 3, 1 };                                      // how often each is turned by TURN

    private readonly WeatherScene _weather = new();
    private WeatherMap? _weatherMap;
    private WeatherMap? _weatherUploaded;
    private GlProgram? _cloudShade, _cloudDome, _cloudPass, _cloudOver, _drops, _bolt;
    private SunShadows? _shelter;
    private uint _cloudNoise, _weatherCube, _domeTex, _shadeTex, _domeFbo, _shadeFbo, _cloudTex, _placeTex, _cloudFbo, _boltVao, _boltVbo;
    private int _cloudWidth, _cloudHeight;
    private WeatherScene.Stroke? _boltOf;
    private bool _weatherOn;
    private double _shadeHalf = 30_000, _weatherClock;

    /// <summary>The weather over the camera, for the status line.</summary>
    public Sky? WeatherHere => _weatherOn ? _weather.Here : null;

    /// <summary>For frames that must depend on nothing but their arguments: the weather asked for, all at once.</summary>
    public void SettleWeather() => _weather.Settle();

    private void MakeWeather()
    {
        if (_cloudPass is not null) return;
        string sky = Version + FrameGlsl + NoiseGlsl + PyramidGlsl + ShadeGlsl + WeatherGlsl.Clouds;
        _cloudShade = new GlProgram(_gl, BuildProgram(_gl, FullscreenVertexSource, sky + WeatherGlsl.ShadeMain));
        _cloudDome = new GlProgram(_gl, BuildProgram(_gl, FullscreenVertexSource, sky + WeatherGlsl.DomeMain));
        _cloudOver = new GlProgram(_gl, BuildProgram(_gl, FullscreenVertexSource, Version + FrameGlsl + PyramidGlsl + ShadeGlsl + WeatherGlsl.OverMain));
        _drops = new GlProgram(_gl, BuildProgram(_gl, Version + FrameGlsl + PyramidGlsl + WeatherGlsl.DropVertexMain,
                                                 Version + FrameGlsl + PyramidGlsl + ShadeGlsl + WeatherGlsl.DropFragmentMain));
        _bolt = new GlProgram(_gl, BuildProgram(_gl, Version + FrameGlsl + WeatherGlsl.BoltVertexMain,
                                                Version + FrameGlsl + PyramidGlsl + ShadeGlsl + WeatherGlsl.BoltFragmentMain));

        // The noise is worked out by the card itself, slice by slice.
        _cloudNoise = _gl.GenTexture();
        _gl.ActiveTexture(TextureUnit.Texture0 + NoiseUnit);
        _gl.BindTexture(TextureTarget.Texture3D, _cloudNoise);
        unsafe { _gl.TexImage3D(TextureTarget.Texture3D, 0, (int)InternalFormat.Rgba8, NoiseRes, NoiseRes, NoiseRes, 0, PixelFormat.Rgba, PixelType.UnsignedByte, null); }
        foreach (var way in new[] { TextureParameterName.TextureWrapS, TextureParameterName.TextureWrapT, TextureParameterName.TextureWrapR })
            _gl.TexParameter(TextureTarget.Texture3D, way, (int)TextureWrapMode.Repeat);
        _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.LinearMipmapLinear);
        _gl.TexParameter(TextureTarget.Texture3D, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        using (var noise = new GlProgram(_gl, BuildProgram(_gl, FullscreenVertexSource, Version + WeatherGlsl.NoiseMain)))
        {
            uint fbo = _gl.GenFramebuffer();
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
            _gl.Viewport(0, 0, NoiseRes, NoiseRes);
            noise.Use();
            _gl.BindVertexArray(_skyVao);
            for (int z = 0; z < NoiseRes; z++)
            {
                _gl.FramebufferTextureLayer(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, _cloudNoise, 0, z);
                noise.SetFloat("uSlice", (z + 0.5f) / NoiseRes);
                _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
            }
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
            _gl.DeleteFramebuffer(fbo);
        }
        _gl.BindTexture(TextureTarget.Texture3D, _cloudNoise);
        _gl.GenerateMipmap(TextureTarget.Texture3D);

        _weatherCube = _gl.GenTexture();
        _gl.ActiveTexture(TextureUnit.Texture0 + WeatherUnit);
        _gl.BindTexture(TextureTarget.TextureCubeMap, _weatherCube);
        _gl.Enable(EnableCap.TextureCubeMapSeamless);
        _gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMinFilter, (int)TextureMinFilter.Linear);
        _gl.TexParameter(TextureTarget.TextureCubeMap, TextureParameterName.TextureMagFilter, (int)TextureMagFilter.Linear);
        foreach (var way in new[] { TextureParameterName.TextureWrapS, TextureParameterName.TextureWrapT, TextureParameterName.TextureWrapR })
            _gl.TexParameter(TextureTarget.TextureCubeMap, way, (int)TextureWrapMode.ClampToEdge);

        (_domeTex, _domeFbo) = Target(DomeRes, DomeRes, InternalFormat.Rgba16f);
        (_shadeTex, _shadeFbo) = Target(ShadeRes, ShadeRes, InternalFormat.R16f);
        // Black and empty until the first sky is drawn: a clear one.
        _cloudPass = new GlProgram(_gl, BuildProgram(_gl, FullscreenVertexSource, sky + WeatherGlsl.CloudMain));
    }

    private unsafe uint ColorTexture(int width, int height, InternalFormat format, bool smooth)
    {
        uint texture = _gl.GenTexture();
        _gl.ActiveTexture(TextureUnit.Texture0 + PlaceUnit);
        _gl.BindTexture(TextureTarget.Texture2D, texture);
        _gl.TexImage2D(TextureTarget.Texture2D, 0, (int)format, (uint)width, (uint)height, 0, PixelFormat.Rgba, PixelType.Float, null);
        int filter = smooth ? (int)TextureMinFilter.Linear : (int)TextureMinFilter.Nearest;
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, filter);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMagFilter, filter);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapS, (int)TextureWrapMode.ClampToEdge);
        _gl.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureWrapT, (int)TextureWrapMode.ClampToEdge);
        return texture;
    }

    private (uint Texture, uint Fbo) Target(int width, int height, InternalFormat format)
    {
        uint texture = ColorTexture(width, height, format, true), fbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
        _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0, TextureTarget.Texture2D, texture, 0);
        if (_gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete)
            throw new InvalidOperationException("weather framebuffer incomplete");
        return (texture, fbo);
    }

    /// <summary>Brings the weather to this moment. The sea it raises is returned.</summary>
    private unsafe SeaState AdvanceWeather(RenderOptions options, Vec3 position, double ground, double unit, double above, double seconds, double dt)
    {
        SeaState set = options.Sea ?? new SeaState();
        WeatherOptions wanted = options.Weather;
        _weatherOn = wanted.Enabled && _weatherMap is not null;
        if (!_weatherOn) return set;
        MakeWeather();
        _weatherClock = seconds;
        _gl.ActiveTexture(TextureUnit.Texture0 + WeatherUnit);
        _gl.BindTexture(TextureTarget.TextureCubeMap, _weatherCube);
        if (_weatherMap!.Advance(seconds * wanted.Pace, options.Season) || !ReferenceEquals(_weatherMap, _weatherUploaded))
        {
            _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 4);
            const int Res = WeatherMap.Res;
            fixed (byte* p = _weatherMap.Pixels)
                for (int face = 0; face < 6; face++)
                    _gl.TexImage2D(TextureTarget.TextureCubeMapPositiveX + face, 0, (int)InternalFormat.Rgba8, Res, Res, 0,
                                   PixelFormat.Rgba, PixelType.UnsignedByte, p + face * Res * Res * 4);
            _weatherUploaded = _weatherMap;
        }
        double lie = Math.Max(_weatherMap.LandAt(position), 0) * unit;
        _weather.Advance(_weatherMap, wanted, set, position, Math.Max(ground, 0), lie, above, seconds, dt);
        // Thicker cloud hangs lower. As footOf in WeatherGlsl.
        double t = Math.Clamp((_weather.Here.Depth - 0.25) / 0.5, 0, 1);
        _cloudFoot = lie + _weather.Lift + 2000 - 1150 * t * t * (3 - 2 * t);
        _weather.Strike(seconds, position, _cloudFoot, at => _groundLayer?.Land?.Ground.At(at, 60).HeightMeters ?? Math.Max(ground, 0));
        return wanted.DrivesSea ? _weather.Here.Sea(set) : set;
    }

    private double _cloudFoot;

    /// <summary>What every program that shades something has to know of the weather.</summary>
    private void WeatherUniforms(GlProgram p, double ground, double above)
    {
        p.SetFloat("uWeatherOn", _weatherOn ? 1f : 0f);
        // Two samplers of different kinds may not point at the same unit, not even in a program that is not using them.
        p.SetInt("skyDome", DomeUnit);
        p.SetInt("cloudShade", ShadeUnit);
        p.SetInt("weatherMap", WeatherUnit);
        p.SetInt("cloudNoise", NoiseUnit);
        if (!_weatherOn)
        {
            _gl.Uniform4(p.L("uAir"), 0f, 0f, 0f, 0f);
            _gl.Uniform4(p.L("uBank"), 0f, 1f, 0f, 0f);
            return;
        }
        void Bind(int unit, TextureTarget target, uint texture)
        {
            _gl.ActiveTexture(TextureUnit.Texture0 + unit);
            _gl.BindTexture(target, texture);
        }
        Bind(DomeUnit, TextureTarget.Texture2D, _domeTex);
        Bind(ShadeUnit, TextureTarget.Texture2D, _shadeTex);
        Bind(WeatherUnit, TextureTarget.TextureCubeMap, _weatherCube);
        Bind(NoiseUnit, TextureTarget.Texture3D, _cloudNoise);

        static double Smooth(double a, double b, double x) { double t = Math.Clamp((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t); }
        Sky s = _weather.Here;
        double eye = Math.Max(ground, 0) + above;
        // Over the clouds, and far over the land, the air is clear.
        double under = 1 - Smooth(_cloudFoot, _cloudFoot + 1500 + 4000 * s.Depth, eye);
        _gl.Uniform4(p.L("uAir"), (float)(s.Cover * s.Cover * under), (float)(s.Gloom * (1 - 0.55 * s.Frozen)), (float)(_weather.Flash * under),
                     (float)s.Rain);
        bool inside = _caves?.Inside != null;
        double mist = 3.0 / 140 * s.Mist * s.Mist, falls = 3.0 / 9000 * s.Rain * (1 + 2.2 * s.Depth) + s.Snow * (3.0 / 3200 + 3.0 / 230 * Smooth(9, 20, s.Wind));
        double thick = (mist + falls) * (1 - Smooth(3000, 14_000, above)) * (inside ? 0.2 : 1) * (_dive > 0 ? 0 : 1);
        double high = mist + falls > 1e-9 ? (mist * 52 + falls * 850) / (mist + falls) : 100;
        _gl.Uniform4(p.L("uBank"), (float)(thick * PlanetRadiusMeters), (float)(high / PlanetRadiusMeters), (float)(_weather.FogLevel / PlanetRadiusMeters), 0f);
        _gl.Uniform4(p.L("uShadeBox"), (float)(PlanetRadiusMeters / _shadeHalf), (float)(-above / PlanetRadiusMeters),
                     (float)((_cloudFoot - Math.Max(ground, 0)) / PlanetRadiusMeters), (float)((_cloudFoot + 700 + 5000 * s.Depth - Math.Max(ground, 0)) / PlanetRadiusMeters));
        Sky a = _weather.Asked;
        _gl.Uniform4(p.L("uAsked"), (float)a.Cover, (float)a.Depth, (float)a.Damp, (float)a.Frozen);
        p.SetFloat("uAskedShare", (float)_weather.AskedShare);
    }

    /// <summary>For the passes that walk through the clouds.</summary>
    private void CloudUniforms(GlProgram p, RenderOptions options, Vec3 position, Vec3 east, Vec3 north, double eyeLevel)
    {
        Vec3 eye = position * (PlanetRadiusMeters + eyeLevel) - _weather.Drift;
        Span<float> at = stackalloc float[3 * CloudTiles.Length];
        for (int i = 0; i < CloudTiles.Length; i++)
        {
            Vec3 q = eye * (1 / CloudTiles[i]);
            for (int k = 0; k < CloudTurns[i]; k++)
                q = new Vec3(0.36 * q.X - 0.80 * q.Y + 0.48 * q.Z, 0.48 * q.X + 0.60 * q.Y + 0.64 * q.Z, -0.80 * q.X + 0.60 * q.Z);
            at[i * 3] = (float)(q.X - Math.Floor(q.X));
            at[i * 3 + 1] = (float)(q.Y - Math.Floor(q.Y));
            at[i * 3 + 2] = (float)(q.Z - Math.Floor(q.Z));
        }
        _gl.Uniform3(p.L("uNoiseAt"), (uint)CloudTiles.Length, at);
        p.SetFloat("uCloudLift", (float)(_weather.Lift / PlanetRadiusMeters));
        p.SetFloat("uClouds", options.Quality switch { RenderQuality.Fast => 26f, RenderQuality.Balanced => 38f, _ => 56f });
        p.SetVec3("uFallLean", (east * _weather.Fall.X + north * _weather.Fall.Y) * (1 / -_weather.Fall.Z));
        if (_weather.Now is { } stroke)
        {
            Vec3 bolt = (stroke.Foot * (PlanetRadiusMeters + _cloudFoot + 700) - position * (PlanetRadiusMeters + eyeLevel)) * (1 / PlanetRadiusMeters);
            _gl.Uniform4(p.L("uBolt"), (float)bolt.X, (float)bolt.Y, (float)bolt.Z, (float)stroke.Glow(_weatherClock));
        }
        else _gl.Uniform4(p.L("uBolt"), 0f, 0f, 0f, 0f);
    }

    /// <summary>The sun the clouds let through, and the sky over the eye. Before the frame, whose target has to be bound again after.</summary>
    private void DrawSkyMaps(Action<GlProgram> shared, RenderOptions options, Vec3 position, Vec3 east, Vec3 north, double eyeLevel)
    {
        if (!_weatherOn) return;
        // From higher up more ground is in view.
        _shadeHalf = Math.Clamp(options.EyeHeightMeters * 5, 26_000, 700_000);
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        _gl.BindVertexArray(_skyVao);
        void Pass(GlProgram p, uint fbo, int size, string name)
        {
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, fbo);
            _gl.Viewport(0, 0, (uint)size, (uint)size);
            p.Use();
            shared(p);
            CloudUniforms(p, options, position, east, north, eyeLevel);
            p.SetFloat(name, size);
            _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        }
        Pass(_cloudShade!, _shadeFbo, ShadeRes, "uShadeRes");
        Pass(_cloudDome!, _domeFbo, DomeRes, "uDomeRes");
        _gl.Enable(EnableCap.DepthTest);
    }

    /// <summary>The clouds, lightning under them, then what falls close by.</summary>
    private unsafe void DrawWeather(Action<GlProgram> shared, Action<GlProgram> screen, Action<float[]> shelterMap, RenderOptions options,
                                    Vec3 position, Vec3 east, Vec3 north, Vec3 forward, float[] viewProjection, double eyeLevel, double above, double pixAng, int rw, int rh)
    {
        if (!_weatherOn) return;
        void Depth(GlProgram p)
        {
            _gl.ActiveTexture(TextureUnit.Texture5);
            _gl.BindTexture(TextureTarget.Texture2D, _depthCopy);
            p.SetInt("depthTex", 5);
        }
        _gl.DepthMask(false);
        _gl.Enable(EnableCap.Blend);

        // ---- clouds, small, then laid over the picture ----
        _clock?.Mark("clouds");
        // From space there is no walk through them, so they can be had finer.
        int across = CloudsAcross(options.Quality) * (eyeLevel > 50_000 ? 2 : 1), small = Math.Max(eyeLevel > 50_000 ? 1 : 2, (int)Math.Ceiling(rw / (double)across)), cw = Math.Max(rw / small, 1), ch = Math.Max(rh / small, 1);
        if (cw != _cloudWidth || ch != _cloudHeight)
        {
            if (_cloudFbo != 0) { _gl.DeleteFramebuffer(_cloudFbo); _gl.DeleteTexture(_cloudTex); _gl.DeleteTexture(_placeTex); }
            (_cloudTex, _cloudFbo) = Target(cw, ch, InternalFormat.Rgba16f);
            _placeTex = ColorTexture(cw, ch, InternalFormat.Rgba32f, false);
            _gl.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment1, TextureTarget.Texture2D, _placeTex, 0);
            ReadOnlySpan<DrawBufferMode> both = [DrawBufferMode.ColorAttachment0, DrawBufferMode.ColorAttachment1];
            _gl.DrawBuffers(2, both);
            if (_gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != GLEnum.FramebufferComplete) throw new InvalidOperationException("cloud framebuffer incomplete");
            (_cloudWidth, _cloudHeight) = (cw, ch);
        }
        _gl.Disable(EnableCap.DepthTest);
        _gl.Disable(EnableCap.Blend);
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _cloudFbo);
        _gl.Viewport(0, 0, (uint)cw, (uint)ch);
        _cloudPass!.Use();
        shared(_cloudPass);
        screen(_cloudPass);
        Depth(_cloudPass);
        CloudUniforms(_cloudPass, options, position, east, north, eyeLevel);
        _cloudPass.SetVec2("uSmall", cw, ch);
        _gl.BindVertexArray(_skyVao);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
        _gl.Viewport(0, 0, (uint)rw, (uint)rh);
        _gl.Enable(EnableCap.Blend);
        _gl.BlendFunc(BlendingFactor.One, BlendingFactor.SrcAlpha);
        _cloudOver!.Use();
        shared(_cloudOver);
        screen(_cloudOver);
        Depth(_cloudOver);
        _cloudOver.SetVec2("uSmall", cw, ch);
        _gl.ActiveTexture(TextureUnit.Texture0 + CloudUnit);
        _gl.BindTexture(TextureTarget.Texture2D, _cloudTex);
        _cloudOver.SetInt("cloudTex", CloudUnit);
        _gl.ActiveTexture(TextureUnit.Texture0 + PlaceUnit);
        _gl.BindTexture(TextureTarget.Texture2D, _placeTex);
        _cloudOver.SetInt("cloudPlace", PlaceUnit);
        _gl.DrawArrays(PrimitiveType.Triangles, 0, 3);
        _gl.Enable(EnableCap.DepthTest);

        // The cloud behind a stroke would hide it, so it comes after. From over the clouds only their glow shows.
        if (eyeLevel < _cloudFoot && _weather.Now is { ToGround: true } stroke && stroke.Glow(_weatherClock) > 0.02)
            DrawBolt(shared, stroke, position, east, north, viewProjection, eyeLevel, pixAng);

        _clock?.Mark("rain");
        DrawDrops(shared, shelterMap, position, forward, east, north, viewProjection, eyeLevel, above, pixAng, rw, rh);
    }

    private unsafe void DrawBolt(Action<GlProgram> shared, WeatherScene.Stroke stroke, Vec3 position, Vec3 east, Vec3 north, float[] viewProjection, double eyeLevel, double pixAng)
    {
        if (_boltVao == 0)
        {
            _boltVao = _gl.GenVertexArray();
            _boltVbo = _gl.GenBuffer();
            _gl.BindVertexArray(_boltVao);
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _boltVbo);
            const uint stride = WeatherScene.Stroke.Floats * sizeof(float);
            (uint Slot, int Size, int At)[] parts = { (0, 3, 0), (1, 3, 3), (2, 2, 6) };
            foreach (var (slot, size, at) in parts)
            {
                _gl.EnableVertexAttribArray(slot);
                _gl.VertexAttribPointer(slot, size, VertexAttribPointerType.Float, false, stride, (void*)(at * sizeof(float)));
                _gl.VertexAttribDivisor(slot, 1);
            }
        }
        _gl.BindVertexArray(_boltVao);
        if (!ReferenceEquals(_boltOf, stroke))
        {
            _gl.BindBuffer(BufferTargetARB.ArrayBuffer, _boltVbo);
            _gl.BufferData<float>(BufferTargetARB.ArrayBuffer, stroke.Pieces.AsSpan(), BufferUsageARB.DynamicDraw);
            _boltOf = stroke;
        }
        Vec3 foot = stroke.Foot * (PlanetRadiusMeters + stroke.Level) - position * (PlanetRadiusMeters + eyeLevel);
        _bolt!.Use();
        shared(_bolt);
        _gl.UniformMatrix4(_bolt.L("uViewProj"), 1, false, viewProjection.AsSpan());
        _gl.Uniform3(_bolt.L("uFoot"), (float)foot.Dot(east), (float)foot.Dot(north), (float)foot.Dot(position));
        _bolt.SetFloat("uPixelAngle", (float)pixAng);
        _bolt.SetFloat("uGlow", (float)Math.Min(stroke.Glow(_weatherClock) * 1.4, 1.2));
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.BlendFunc(BlendingFactor.One, BlendingFactor.One);
        // The brighter of the two and not their sum, or every joint in it would shine like a bead.
        _gl.BlendEquation(BlendEquationModeEXT.Max);
        _gl.DrawArraysInstanced(PrimitiveType.Triangles, 0, 6, (uint)(stroke.Pieces.Length / WeatherScene.Stroke.Floats));
        _gl.BlendEquation(BlendEquationModeEXT.FuncAdd);
    }

    /// <summary>Boxes of drops one inside another: the near one small and dense, the far one wide, with drops that stand for many.</summary>
    private static readonly (Vec3 Box, int Rain, float RainWide, float RainShown, int Snow, float SnowWide, float SnowShown)[] DropBoxes =
    {
        (new Vec3(13, 13, 11), 4200, 0.0022f, 0.42f, 9000, 0.0042f, 1.0f),
        (new Vec3(42, 42, 30), 11000, 0.0050f, 0.34f, 26000, 0.0085f, 1.0f),
        (new Vec3(130, 130, 74), 15000, 0.0135f, 0.26f, 36000, 0.0220f, 0.95f)
    };

    private void DrawDrops(Action<GlProgram> shared, Action<float[]> shelterMap, Vec3 position, Vec3 forward, Vec3 east, Vec3 north,
                           float[] viewProjection, double eyeLevel, double above, double pixAng, int rw, int rh)
    {
        Sky s = _weather.Here;
        bool snow = s.Frozen > 0.5;
        double much = Math.Max(s.Rain, s.Snow);
        if (much < 0.01 || eyeLevel > _cloudFoot) return;

        bool sheltered = above < 400;
        if (sheltered)
        {
            _shelter ??= new SunShadows(_gl, 1024, new[] { 70.0 });
            _gl.Disable(EnableCap.Blend);
            _shelter.Render(position, position, eyeLevel, above, forward - position * forward.Dot(position), true, (_, matrix) => shelterMap(matrix));
            _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _fbo);
            _gl.Viewport(0, 0, (uint)rw, (uint)rh);
            _gl.Enable(EnableCap.Blend);
            _gl.DepthMask(false);
        }
        _drops!.Use();
        shared(_drops);
        _gl.UniformMatrix4(_drops.L("uViewProj"), 1, false, viewProjection.AsSpan());
        _drops.SetFloat("uPixelAngle", (float)pixAng);
        _drops.SetFloat("uClock", (float)(_weatherClock % 3600));
        _drops.SetInt("uSheltered", sheltered ? 1 : 0);
        _drops.SetInt("shelterMap", ShelterUnit);
        if (sheltered) _shelter!.BindShelter(_drops.L, ShelterUnit);
        Vec3 fall = _weather.Fall;
        _gl.Uniform3(_drops.L("uFall"), (float)fall.X, (float)fall.Y, (float)fall.Z);

        Vec3 delta = position - _pyramid!.Anchor;
        var eye = new Vec3(delta.Dot(east) * PlanetRadiusMeters, delta.Dot(north) * PlanetRadiusMeters, eyeLevel);
        var ahead = new Vec3(forward.Dot(east), forward.Dot(north), forward.Dot(position)) * 0.34;
        _gl.Enable(EnableCap.DepthTest);
        _gl.DepthFunc(DepthFunction.Lequal);
        _gl.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);
        _gl.BindVertexArray(_skyVao);
        static double Part(double x) => x - Math.Floor(x);
        for (int i = DropBoxes.Length - 1; i >= 0; i--)
        {
            var d = DropBoxes[i];
            Vec3 at = _weather.Fallen - eye;
            _gl.Uniform3(_drops.L("uBox"), (float)d.Box.X, (float)d.Box.Y, (float)d.Box.Z);
            _gl.Uniform3(_drops.L("uBoxAt"), (float)Part(at.X / d.Box.X), (float)Part(at.Y / d.Box.Y), (float)Part(at.Z / d.Box.Z));
            _gl.Uniform3(_drops.L("uAhead"), (float)ahead.X, (float)ahead.Y, (float)ahead.Z);
            _gl.Uniform4(_drops.L("uDrop"), snow ? d.SnowWide : d.RainWide, snow ? 1f / 170 : 1f / 42, snow ? d.SnowShown : d.RainShown, snow ? 1f : 0f);
            int count = (int)((snow ? d.Snow : d.Rain) * Math.Min(much * (0.6 + 0.4 * s.Wind / 15), 1.2));
            _gl.DrawArrays(PrimitiveType.Triangles, 0, (uint)(count * 6));
        }
    }

    private void DisposeWeather()
    {
        foreach (GlProgram? p in new[] { _cloudShade, _cloudDome, _cloudPass, _cloudOver, _drops, _bolt }) p?.Dispose();
        foreach (uint t in new[] { _cloudNoise, _weatherCube, _domeTex, _shadeTex, _cloudTex, _placeTex }) if (t != 0) _gl.DeleteTexture(t);
        foreach (uint f in new[] { _domeFbo, _shadeFbo, _cloudFbo }) if (f != 0) _gl.DeleteFramebuffer(f);
        if (_boltVao != 0) { _gl.DeleteVertexArray(_boltVao); _gl.DeleteBuffer(_boltVbo); }
        _shelter?.Dispose();
    }
}
