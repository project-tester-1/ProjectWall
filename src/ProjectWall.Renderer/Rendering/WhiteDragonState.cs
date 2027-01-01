using System.Numerics;

namespace ProjectWall.Renderer.Rendering;

internal sealed class WhiteDragonState
{
    public const int JointCount = 16;
    private readonly Vector2[] _joints = new Vector2[JointCount];
    private bool _initialized;
    private float _phase;
    private float _flapPhase;
    private float _lightningTimer;
    private float _lightningAge = 10f;
    private float _lightningSeed = 1.0f;

    public float FlapPhase => _flapPhase;
    public float LightningAge => _lightningAge;
    public float LightningSeed => _lightningSeed;

    public WhiteDragonState()
    {
        Reset();
    }

    public void Reset()
    {
        for (var i = 0; i < JointCount; i++)
            _joints[i] = new Vector2(0.5f - i * 0.024f, 0.5f);
        _phase = 0f;
        _flapPhase = 0f;
        _lightningTimer = 1.2f;
        _lightningAge = 10f;
        _lightningSeed = 1.37f;
        _initialized = true;
    }

    public void Step(float dt, float aspect, float cursorX, float cursorY, float speed, bool cursorReactive, Span<Vector4> outPacked8)
    {
        if (!_initialized)
            Reset();

        var moveSpeed = speed * 0.5f;
        dt = Math.Clamp(dt, 0.001f, 0.1f);
        _phase += dt * 4.2f * moveSpeed;
        _flapPhase += dt * 5.2f * speed;

        _lightningTimer -= dt;
        _lightningAge += dt;
        if (_lightningTimer <= 0f)
        {
            _lightningTimer = 2.4f + (MathF.Sin(_phase * 1.73f) * 0.5f + 0.5f) * 1.4f;
            _lightningAge = 0f;
            _lightningSeed = (_lightningSeed * 1.61803f + 0.37f) % 100f;
        }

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
        var followRate = Math.Clamp(dt * (3.8f + dist * 5.2f) * moveSpeed, 0.015f, 0.35f);
        if (dist > 0.002f)
        {
            var dir = toTarget / dist;
            var perp = new Vector2(-dir.Y, dir.X);
            var swim = perp * MathF.Sin(_phase * 0.85f) * Math.Min(0.016f, dist * 0.14f);
            head += toTarget * followRate + swim * dt * 3.5f;
        }
        else
        {
            head += new Vector2(MathF.Cos(_phase * 0.65f), MathF.Sin(_phase * 0.65f)) * 0.0012f;
        }

        _joints[0] = head;

        const float segLen = 0.036f;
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
            var tNorm = i / (float)JointCount;
            var wave = MathF.Sin(_phase * 0.85f - i * 0.44f) * 0.0022f * (0.20f + tNorm);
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
