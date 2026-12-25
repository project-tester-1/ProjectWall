using System.Numerics;

namespace ProjectWall.Renderer.Rendering;

internal sealed class RetroArcadeState
{
    private const int TotalAliens = 22;
    private int _aliveMask = (1 << TotalAliens) - 1;
    private float _playerX = 0.5f;
    private float _bulletX;
    private float _bulletY = -1f;
    private bool _bulletActive;
    private float _lastClickAge = 10f;
    private float _autoFireCooldown;
    private int _score;
    private int _level = 1;
    private float _time;

    public int Level => _level;

    public Vector4 Step(float dt, float cursorX, float clickAge, float speed, bool cursorReactive)
    {
        _time += dt * speed;
        var levelSpeed = speed * (1f + (_level - 1) * 0.16f);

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
            _autoFireCooldown = Math.Max(0.28f, 0.65f - (_level - 1) * 0.04f);
        }

        if (_bulletActive)
        {
            _bulletY -= dt * (1.15f + (_level - 1) * 0.08f) * speed;
            if (_bulletY < 0.08f)
                _bulletActive = false;
            else
                CheckAlienHits();
        }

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

    private void CheckAlienHits()
    {
        var swayX = MathF.Sin(_time * (1.0f + (_level - 1) * 0.2f)) * 0.045f;
        for (var i = 0; i < TotalAliens; i++)
        {
            if ((_aliveMask & (1 << i)) == 0)
                continue;

            var (ax, ay) = GetAlienCenter(i, _level, swayX);
            if (MathF.Abs(_bulletX - ax) < 0.026f && MathF.Abs(_bulletY - ay) < 0.028f)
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
