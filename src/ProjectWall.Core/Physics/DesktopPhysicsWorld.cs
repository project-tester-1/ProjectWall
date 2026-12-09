namespace ProjectWall.Core.Physics;

public readonly record struct ColliderRect(int Left, int Top, int Right, int Bottom, bool IsIcon)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

public struct PhysicsParticle
{
    public float X;
    public float Y;
    public float Vx;
    public float Vy;
    public float Radius;
    public byte Alpha;
}

public sealed class DesktopPhysicsWorld
{
    private readonly ParticleRng _rng = new(0x5EED1234u);
    private readonly PhysicsParticle[] _particles;
    private ColliderRect[] _colliders = [];
    private int _width;
    private int _height;
    private bool _initialized;

    public ReadOnlySpan<PhysicsParticle> Particles => _particles;

    public DesktopPhysicsWorld(int particleCount = 72)
    {
        _particles = new PhysicsParticle[Math.Clamp(particleCount, 1, 256)];
    }

    public void UpdateColliders(IReadOnlyList<ColliderRect> colliders)
    {
        if (colliders.Count == 0)
        {
            _colliders = [];
            return;
        }

        _colliders = new ColliderRect[colliders.Count];
        for (var i = 0; i < colliders.Count; i++)
            _colliders[i] = colliders[i];
    }

    public void Step(float dtSeconds, int width, int height, int? cursorX = null, int? cursorY = null)
    {
        if (width <= 0 || height <= 0)
            return;

        if (!_initialized || _width != width || _height != height)
        {
            _width = width;
            _height = height;
            InitializeParticles();
            _initialized = true;
        }

        var dt = Math.Clamp(dtSeconds, 0.001f, 0.05f);

        for (var i = 0; i < _particles.Length; i++)
        {
            ref var p = ref _particles[i];

            // Gentle ambient drift with subtle downward gravity.
            p.Vy += 18f * dt;
            p.Vx *= 0.996f;
            p.Vy = Math.Clamp(p.Vy, -180f, 140f);

            if (cursorX.HasValue && cursorY.HasValue)
            {
                var dx = p.X - cursorX.Value;
                var dy = p.Y - cursorY.Value;
                var distSq = dx * dx + dy * dy;
                if (distSq > 1f && distSq < 14400f)
                {
                    var invDist = 1f / MathF.Sqrt(distSq);
                    var push = (120f - 1f / invDist) * 1.4f * dt;
                    p.Vx += dx * invDist * push;
                    p.Vy += dy * invDist * push;
                }
            }

            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;

            if (p.X < p.Radius)
            {
                p.X = p.Radius;
                p.Vx = MathF.Abs(p.Vx) * 0.7f;
            }
            else if (p.X > _width - p.Radius)
            {
                p.X = _width - p.Radius;
                p.Vx = -MathF.Abs(p.Vx) * 0.7f;
            }

            if (p.Y > _height + p.Radius)
            {
                p.Y = -p.Radius;
                p.X = _rng.NextFloat() * _width;
                p.Vx = (_rng.NextFloat() - 0.5f) * 36f;
                p.Vy = 24f + _rng.NextFloat() * 32f;
            }
            else if (p.Y < -p.Radius * 2)
            {
                p.Y = _height - p.Radius;
            }

            ResolveColliderCollisions(ref p);
        }
    }

    private void ResolveColliderCollisions(ref PhysicsParticle p)
    {
        for (var c = 0; c < _colliders.Length; c++)
        {
            ref readonly var box = ref _colliders[c];
            if (box.Width <= 0 || box.Height <= 0)
                continue;

            var closestX = Math.Clamp(p.X, box.Left, box.Right);
            var closestY = Math.Clamp(p.Y, box.Top, box.Bottom);
            var dx = p.X - closestX;
            var dy = p.Y - closestY;
            var distSq = dx * dx + dy * dy;

            if (distSq >= p.Radius * p.Radius)
                continue;

            // Push particle out along the shortest axis of penetration.
            var overlapLeft = MathF.Abs(p.X - box.Left);
            var overlapRight = MathF.Abs(box.Right - p.X);
            var overlapTop = MathF.Abs(p.Y - box.Top);
            var overlapBottom = MathF.Abs(box.Bottom - p.Y);

            var minOverlap = MathF.Min(MathF.Min(overlapLeft, overlapRight), MathF.Min(overlapTop, overlapBottom));
            var restitution = box.IsIcon ? 0.65f : 0.45f;

            if (minOverlap == overlapTop)
            {
                p.Y = box.Top - p.Radius;
                p.Vy = -MathF.Abs(p.Vy) * restitution - 8f;
                p.Vx += (_rng.NextFloat() - 0.5f) * 20f;
            }
            else if (minOverlap == overlapBottom)
            {
                p.Y = box.Bottom + p.Radius;
                p.Vy = MathF.Abs(p.Vy) * restitution;
            }
            else if (minOverlap == overlapLeft)
            {
                p.X = box.Left - p.Radius;
                p.Vx = -MathF.Abs(p.Vx) * restitution;
            }
            else
            {
                p.X = box.Right + p.Radius;
                p.Vx = MathF.Abs(p.Vx) * restitution;
            }
        }
    }

    private void InitializeParticles()
    {
        for (var i = 0; i < _particles.Length; i++)
        {
            _particles[i] = new PhysicsParticle
            {
                X = _rng.NextFloat() * _width,
                Y = _rng.NextFloat() * _height,
                Vx = (_rng.NextFloat() - 0.5f) * 32f,
                Vy = 20f + _rng.NextFloat() * 40f,
                Radius = 3f + _rng.NextFloat() * 3.5f,
                Alpha = (byte)(120 + (int)(_rng.NextFloat() * 110))
            };
        }
    }

    private sealed class ParticleRng(uint seed)
    {
        private uint _state = seed;

        public float NextFloat()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0x00FFFFFF) / 16777216f;
        }
    }
}
