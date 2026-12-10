using ProjectWall.Core;
using ProjectWall.Core.Media;
using ProjectWall.Core.Physics;

namespace ProjectWall.Renderer.Rendering;

internal sealed class PhysicsFrameCompositor
{
    private readonly byte _accentB;
    private readonly byte _accentG;
    private readonly byte _accentR;
    private byte[] _baseBgra = [];
    private byte[] _compositeBgra = [];
    private int _width;
    private int _height;
    private int _stride;

    public PhysicsFrameCompositor()
    {
        var accent = ColorTranslator.FromHtml(AppDefaults.ColorAccent);
        _accentB = accent.B;
        _accentG = accent.G;
        _accentR = accent.R;
    }

    public void SetBaseCanvas(int width, int height, byte[]? baseFrameBgra = null)
    {
        _width = Math.Max(1, width);
        _height = Math.Max(1, height);
        _stride = _width * 4;
        var totalBytes = _stride * _height;

        if (_baseBgra.Length != totalBytes)
            _baseBgra = new byte[totalBytes];
        if (_compositeBgra.Length != totalBytes)
            _compositeBgra = new byte[totalBytes];

        if (baseFrameBgra is not null && baseFrameBgra.Length >= totalBytes)
        {
            Buffer.BlockCopy(baseFrameBgra, 0, _baseBgra, 0, totalBytes);
            return;
        }

        var bg = ColorTranslator.FromHtml(AppDefaults.ColorBackground);
        for (var i = 0; i < totalBytes; i += 4)
        {
            _baseBgra[i] = bg.B;
            _baseBgra[i + 1] = bg.G;
            _baseBgra[i + 2] = bg.R;
            _baseBgra[i + 3] = 255;
        }
    }

    public void Clear()
    {
        _baseBgra = [];
        _compositeBgra = [];
        _width = 0;
        _height = 0;
        _stride = 0;
    }

    public DecodedFrame Compose(ReadOnlySpan<PhysicsParticle> particles)
    {
        if (_baseBgra.Length == 0)
            return default;

        Buffer.BlockCopy(_baseBgra, 0, _compositeBgra, 0, _baseBgra.Length);

        for (var i = 0; i < particles.Length; i++)
        {
            ref readonly var p = ref particles[i];
            DrawSoftParticle((int)p.X, (int)p.Y, (int)MathF.Ceiling(p.Radius), p.Alpha);
        }

        return new DecodedFrame(_compositeBgra, _width, _height, _stride, TimeSpan.Zero);
    }

    private void DrawSoftParticle(int cx, int cy, int radius, byte maxAlpha)
    {
        var rSq = radius * radius;
        if (rSq <= 0)
            return;

        var minX = Math.Max(0, cx - radius);
        var maxX = Math.Min(_width - 1, cx + radius);
        var minY = Math.Max(0, cy - radius);
        var maxY = Math.Min(_height - 1, cy + radius);

        for (var y = minY; y <= maxY; y++)
        {
            var dy = y - cy;
            var rowOffset = y * _stride;
            for (var x = minX; x <= maxX; x++)
            {
                var dx = x - cx;
                var distSq = dx * dx + dy * dy;
                if (distSq > rSq)
                    continue;

                var falloff = 255 - (distSq * 255 / rSq);
                var alpha = (maxAlpha * falloff) >> 8;
                if (alpha <= 0)
                    continue;

                var idx = rowOffset + x * 4;
                var invAlpha = 255 - alpha;
                _compositeBgra[idx] = (byte)((_baseBgra[idx] * invAlpha + _accentB * alpha) >> 8);
                _compositeBgra[idx + 1] = (byte)((_baseBgra[idx + 1] * invAlpha + _accentG * alpha) >> 8);
                _compositeBgra[idx + 2] = (byte)((_baseBgra[idx + 2] * invAlpha + _accentR * alpha) >> 8);
            }
        }
    }
}
