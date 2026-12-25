using System.Numerics;
using ProjectWall.Core.Media;

namespace ProjectWall.Renderer.Rendering;

internal sealed class RetroArcadeState
{
    private const int TotalAliens = 22;
    private int _aliveMask = (1 << TotalAliens) - 1;
    private float _playerX = 0.5f;
    private float _bulletX;
    private float _bulletY = -1f;
    private bool _bulletActive;
    private float _enemyBulletX;
    private float _enemyBulletY = -1f;
    private bool _enemyBulletActive;
    private float _enemyFireCooldown = 1.6f;
    private float _shieldFlash;
    private float _lastClickAge = 10f;
    private float _autoFireCooldown;
    private int _score;
    private int _level = 1;
    private float _time;
    private uint _rng = 0x5EED42u;

    public int Level => _level;
    public float EnemyBulletPacked => _enemyBulletActive
        ? MathF.Floor(Math.Clamp(_enemyBulletX, 0f, 0.999f) * 1000f) + Math.Clamp(_enemyBulletY, 0.001f, 0.998f)
        : -1f;
    public float ShieldFlash => _shieldFlash;

    public Vector4 Step(float dt, float cursorX, float clickAge, float speed, bool cursorReactive, GameDifficulty difficulty = GameDifficulty.Normal)
    {
        dt = Math.Clamp(dt, 0.001f, 0.1f);
        var (swayMul, rampMul, baseCooldown, minCooldown, hitX, hitY, enemyGap, enemySpeed) = difficulty switch
        {
            GameDifficulty.Easy => (0.72f, 0.08f, 0.38f, 0.22f, 0.032f, 0.034f, 999f, 0f),
            GameDifficulty.Hard => (1.35f, 0.24f, 0.78f, 0.36f, 0.021f, 0.023f, 0.95f, 0.58f),
            _ => (1.00f, 0.16f, 0.62f, 0.28f, 0.026f, 0.028f, 2.20f, 0.42f)
        };

        _time += dt * speed * swayMul;
        _shieldFlash = Math.Max(0f, _shieldFlash - dt * 2.5f);
        var levelSpeed = speed * (1f + (_level - 1) * rampMul);

        var targetX = cursorReactive
            ? Math.Clamp(cursorX, 0.08f, 0.92f)
            : 0.5f + MathF.Sin(_time * 1.35f) * 0.28f;

        _playerX += (targetX - _playerX) * Math.Clamp(dt * 12f, 0.05f, 1f);

        var clicked = clickAge < _lastClickAge && clickAge < 0.25f;
        _lastClickAge = clickAge;
        _autoFireCooldown -= dt * levelSpeed;

        if (!_bulletActive && (clicked || _autoFireCooldown <= 0f))
        {
            _bulletActive = true;
            _bulletX = _playerX;
            _bulletY = 0.83f;
            _autoFireCooldown = Math.Max(minCooldown, baseCooldown - (_level - 1) * 0.035f);
        }

        if (_bulletActive)
        {
            _bulletY -= dt * (1.15f + (_level - 1) * 0.08f) * speed;
            if (_bulletY < 0.08f)
                _bulletActive = false;
            else
                CheckAlienHits(hitX, hitY, swayMul);
        }

        if (difficulty != GameDifficulty.Easy)
            StepEnemyFire(dt, speed, swayMul, enemyGap, enemySpeed);
        else
            _enemyBulletActive = false;

        if (_aliveMask == 0)
        {
            _level = _level >= 99 ? 1 : _level + 1;
            _aliveMask = (1 << TotalAliens) - 1;
        }

        var packedBullet = _bulletActive
            ? MathF.Floor(Math.Clamp(_bulletX, 0f, 0.999f) * 1000f) + Math.Clamp(_bulletY, 0.001f, 0.998f)
            : -1f;

        return new Vector4(_playerX, _score, _aliveMask, packedBullet);
    }

    private void StepEnemyFire(float dt, float speed, float swayMul, float enemyGap, float enemySpeed)
    {
        if (_enemyBulletActive)
        {
            _enemyBulletY += dt * (enemySpeed + (_level - 1) * 0.03f) * speed;
            if (MathF.Abs(_enemyBulletX - _playerX) < 0.025f && MathF.Abs(_enemyBulletY - 0.86f) < 0.028f)
            {
                _enemyBulletActive = false;
                _shieldFlash = 1.0f;
                _score = Math.Max(0, _score - 150);
            }
            else if (_enemyBulletY > 0.95f)
            {
                _enemyBulletActive = false;
            }
            return;
        }

        _enemyFireCooldown -= dt * speed * (1f + (_level - 1) * 0.08f);
        if (_enemyFireCooldown > 0f || _aliveMask == 0)
            return;

        _enemyFireCooldown = Math.Max(0.45f, enemyGap - (_level - 1) * 0.05f);
        var swayX = MathF.Sin(_time * (1.0f + (_level - 1) * 0.2f)) * 0.045f * swayMul;

        for (var attempt = 0; attempt < 12; attempt++)
        {
            _rng = _rng * 1664525u + 1013904223u;
            var idx = (int)((_rng >> 16) % TotalAliens);
            if ((_aliveMask & (1 << idx)) == 0)
                continue;

            var (ax, ay) = GetAlienCenter(idx, _level, swayX);
            _enemyBulletX = ax;
            _enemyBulletY = ay + 0.03f;
            _enemyBulletActive = true;
            break;
        }
    }

    private void CheckAlienHits(float hitX, float hitY, float swayMul)
    {
        var swayX = MathF.Sin(_time * (1.0f + (_level - 1) * 0.2f)) * 0.045f * swayMul;
        for (var i = 0; i < TotalAliens; i++)
        {
            if ((_aliveMask & (1 << i)) == 0)
                continue;

            var (ax, ay) = GetAlienCenter(i, _level, swayX);
            if (MathF.Abs(_bulletX - ax) < hitX && MathF.Abs(_bulletY - ay) < hitY)
            {
                _aliveMask &= ~(1 << i);
                _bulletActive = false;
                var pts = (i < 4 ? 400 : i < 12 ? 160 : 100) + (_level - 1) * 20;
                _score = (_score + pts) % 999900;
                break;
            }
        }
    }

    private static (float X, float Y) GetAlienCenter(int index, int level, float swayX)
    {
        var pattern = (level - 1) % 4;
        float x, y;
        if (index < 4)
        {
            x = 0.41f + index * 0.06f;
            y = pattern == 2 ? 0.16f + MathF.Abs(index - 1.5f) * 0.02f : 0.18f;
        }
        else if (index < 12)
        {
            var c = index - 4;
            x = 0.31f + c * 0.054f;
            y = pattern switch
            {
                1 => 0.23f + MathF.Abs(c - 3.5f) * 0.016f,
                2 => 0.28f - MathF.Abs(c - 3.5f) * 0.012f,
                _ => 0.26f
            };
        }
        else
        {
            var b = index - 12;
            x = 0.26f + b * 0.053f;
            y = pattern == 3 ? 0.32f + ((b % 2) * 0.03f) : 0.34f;
        }

        return (x + swayX, y);
    }
}
