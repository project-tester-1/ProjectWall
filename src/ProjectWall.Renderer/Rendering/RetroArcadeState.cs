using System.Numerics;

namespace ProjectWall.Renderer.Rendering;

internal sealed class RetroArcadeState
{
    private const int TotalAliens = 22; // Row0: 4 bosses, Row1: 8 butterflies, Row2: 10 bees
    private int _aliveMask = (1 << TotalAliens) - 1;
    private float _playerX = 0.5f;
    private float _bulletX;
    private float _bulletY = -1f;
    private bool _bulletActive;
    private float _lastClickAge = 10f;
    private float _autoFireCooldown;
    private int _score;

    public Vector4 Step(float dt, float cursorX, float clickAge, float speed, bool cursorReactive)
    {
        var targetX = cursorReactive
            ? Math.Clamp(cursorX, 0.08f, 0.92f)
            : 0.5f + MathF.Sin(Environment.TickCount64 * 0.0015f * speed) * 0.25f;

        _playerX += (targetX - _playerX) * Math.Clamp(dt * 12f, 0.05f, 1f);

        var clicked = clickAge < _lastClickAge && clickAge < 0.25f;
        _lastClickAge = clickAge;
        _autoFireCooldown -= dt * speed;

        if (!_bulletActive && (clicked || _autoFireCooldown <= 0f))
        {
            _bulletActive = true;
            _bulletX = _playerX;
            _bulletY = 0.83f; // top-down UVs: 0 is top, 1 is bottom
            _autoFireCooldown = 0.65f;
        }

        if (_bulletActive)
        {
            _bulletY -= dt * 1.15f * speed;
            if (_bulletY < 0.08f)
            {
                _bulletActive = false;
            }
            else
            {
                CheckAlienHits();
            }
        }

        if (_aliveMask == 0)
            _aliveMask = (1 << TotalAliens) - 1;

        var packedBullet = _bulletActive
            ? MathF.Floor(Math.Clamp(_bulletX, 0f, 0.999f) * 1000f) + Math.Clamp(_bulletY, 0.001f, 0.998f)
            : -1f;

        return new Vector4(_playerX, _score, _aliveMask, packedBullet);
    }

    private void CheckAlienHits()
    {
        for (var i = 0; i < TotalAliens; i++)
        {
            if ((_aliveMask & (1 << i)) == 0)
                continue;

            var (ax, ay) = GetAlienCenter(i);
            if (MathF.Abs(_bulletX - ax) < 0.026f && MathF.Abs(_bulletY - ay) < 0.028f)
            {
                _aliveMask &= ~(1 << i);
                _bulletActive = false;
                _score = (_score + (i < 4 ? 400 : i < 12 ? 160 : 100)) % 999900;
                break;
            }
        }
    }

    private static (float X, float Y) GetAlienCenter(int index)
    {
        if (index < 4)
            return (0.41f + index * 0.06f, 0.18f);

        if (index < 12)
        {
            var c = index - 4;
            return (0.31f + c * 0.054f, 0.26f);
        }

        var b = index - 12;
        return (0.26f + b * 0.053f, 0.34f);
    }
}
