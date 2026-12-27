using System.Numerics;

namespace ProjectWall.Renderer.Rendering;

internal sealed class WhiteDragonState
{
    public const int JointCount = 16;
    private readonly Vector2[] _joints = new Vector2[JointCount];
    private bool _initialized;
    private float _phase;

    public WhiteDragonState()
    {
        Reset();
    }

    public void Reset()
    {
        for (var i = 0; i < JointCount; i++)
            _joints[i] = new Vector2(0.5f - i * 0.024f, 0.5f);
        _initialized = true;
    }

    public void Step(float dt, float aspect, float cursorX, float cursorY, float speed, bool cursorReactive, Span<Vector4> outPacked8)
    {
        if (!_initialized)
            Reset();

        _phase += dt * 4.2f * speed;

        Vector2 target;
        if (cursorReactive)
        {
            target = new Vector2((cursorX - 0.5f) * aspect, cursorY - 0.5f);
        }
        else
        {
            var t = _phase * 0.35f;
            target = new Vector2(MathF.Sin(t) * 0.42f * aspect, MathF.Sin(t * 2f) * 0.24f);
        }

        var head = _joints[0];
        var toTarget = target - head;
        var dist = toTarget.Length();
        var followRate = Math.Clamp(dt * (4.5f + dist * 6.0f) * speed, 0.02f, 0.45f);
        if (dist > 0.002f)
        {
            var dir = toTarget / dist;
            var perp = new Vector2(-dir.Y, dir.X);
            var swim = perp * MathF.Sin(_phase) * Math.Min(0.014f, dist * 0.15f);
            head += toTarget * followRate + swim * dt * 8f;
        }
        else
        {
            head += new Vector2(MathF.Cos(_phase * 0.7f), MathF.Sin(_phase * 0.7f)) * 0.0008f;
        }

        _joints[0] = head;

        const float segLen = 0.044f;
        for (var i = 1; i < JointCount; i++)
        {
            var prev = _joints[i - 1];
            var cur = _joints[i];
            var delta = cur - prev;
            var len = delta.Length();
            if (len < 1e-5f)
                delta = new Vector2(-1f, 0f);
            else
                delta /= len;

            var perp = new Vector2(-delta.Y, delta.X);
            var wave = MathF.Sin(_phase - i * 0.52f) * 0.0028f * (0.25f + i / (float)JointCount);
            _joints[i] = prev + delta * segLen + perp * wave;
        }

        for (var i = 0; i < 8; i++)
        {
            var a = _joints[i * 2];
            var b = _joints[i * 2 + 1];
            outPacked8[i] = new Vector4(a.X, a.Y, b.X, b.Y);
        }
    }
}
