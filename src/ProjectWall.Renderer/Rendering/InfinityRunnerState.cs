using System.Numerics;
using ProjectWall.Core.Media;

namespace ProjectWall.Renderer.Rendering;

internal sealed class InfinityRunnerState
{
    public const int VisibleSegments = 8;
    public const int ZoneVariantCount = 10;
    public const float SegmentLength = 6.0f;

    private readonly Vector4[] _segments = new Vector4[VisibleSegments];
    private float _playerX;
    private float _steerTilt;
    private float _distance;
    private float _elapsed;
    private float _currentSpeed = 1.0f;
    private float _boostFlash;
    private float _hitFlash;
    private int _lastChunkIndex = -1;
    private int _lastZoneType = -1;
    private uint _rng = 0x9E3779B9u;

    public float PlayerX => _playerX;
    public float Distance => _distance;
    public float CurrentSpeed => _currentSpeed;
    public float SteerTilt => _steerTilt;
    public float BoostFlash => _boostFlash;
    public float HitFlash => _hitFlash;
    public IReadOnlyList<Vector4> Segments => _segments;

    public InfinityRunnerState()
    {
        Reset();
    }

    public void Reset()
    {
        _playerX = 0f;
        _steerTilt = 0f;
        _distance = 0f;
        _elapsed = 0f;
        _currentSpeed = 1.0f;
        _boostFlash = 0f;
        _hitFlash = 0f;
        _lastChunkIndex = 0;
        _lastZoneType = 2;
        _rng = 0x9E3779B9u;

        // Start cleanly on a cyan boost straightaway followed by varied obstacle zones.
        _segments[0] = new Vector4(2f, 0f, 0.25f, 1f);
        for (var i = 1; i < VisibleSegments; i++)
            _segments[i] = GenerateNextSegment(i);
    }

    public Vector4 Step(
        float dt,
        float cursorX,
        float speedSetting,
        bool cursorReactive,
        GameDifficulty difficulty,
        Span<Vector4> outZones)
    {
        dt = Math.Clamp(dt, 0.001f, 0.1f);
        speedSetting = Math.Clamp(speedSetting, 0.2f, 2.5f);
        _elapsed += dt;

        var (baseVel, maxRamp, rampRate, steerRange) = difficulty switch
        {
            GameDifficulty.Easy => (0.85f, 0.85f, 0.0022f, 1.28f),
            GameDifficulty.Hard => (1.45f, 1.95f, 0.0056f, 1.48f),
            _ => (1.15f, 1.35f, 0.0038f, 1.38f)
        };

        var progressiveRamp = 1.0f + MathF.Min(maxRamp, _distance * rampRate);
        _boostFlash = Math.Max(0f, _boostFlash - dt * 1.45f);
        _hitFlash = Math.Max(0f, _hitFlash - dt * 2.4f);

        _currentSpeed = speedSetting * baseVel * progressiveRamp * (1.0f + _boostFlash * 0.36f);
        _distance += dt * _currentSpeed * 7.2f;

        var targetX = cursorReactive
            ? Math.Clamp((cursorX - 0.5f) * 2.0f * steerRange, -steerRange, steerRange)
            : MathF.Sin(_elapsed * 0.85f) * 0.72f;

        var prevX = _playerX;
        _playerX += (targetX - _playerX) * Math.Clamp(dt * 11.0f, 0.05f, 1.0f);
        var velX = (_playerX - prevX) / dt;
        var targetTilt = Math.Clamp(velX * 0.055f, -0.22f, 0.22f);
        _steerTilt += (targetTilt - _steerTilt) * Math.Clamp(dt * 10.0f, 0.05f, 1.0f);

        var chunkIndex = (int)MathF.Floor(_distance / SegmentLength);
        var chunkFrac = (_distance / SegmentLength) - chunkIndex;

        while (_lastChunkIndex < chunkIndex)
        {
            _lastChunkIndex++;
            for (var i = 0; i < VisibleSegments - 1; i++)
                _segments[i] = _segments[i + 1];
            _segments[VisibleSegments - 1] = GenerateNextSegment(_lastChunkIndex + VisibleSegments - 1);
        }

        EvaluateFrontZoneTriggers(chunkFrac);

        for (var i = 0; i < Math.Min(outZones.Length, VisibleSegments); i++)
            outZones[i] = _segments[i];

        return new Vector4(_playerX, _distance / SegmentLength, _currentSpeed, _boostFlash);
    }

    private void EvaluateFrontZoneTriggers(float chunkFrac)
    {
        var front = _segments[0];
        var zoneType = (int)MathF.Round(front.X);
        var laneOffset = front.Y;

        if ((zoneType == 2 || zoneType == 7) && chunkFrac is > 0.28f and < 0.44f && MathF.Abs(_playerX - laneOffset * 0.5f) < 0.65f)
        {
            _boostFlash = Math.Max(_boostFlash, 0.95f);
        }
        else if (zoneType == 3 && chunkFrac is > 0.42f and < 0.56f)
        {
            var blockedRight = laneOffset >= 0f;
            if ((blockedRight && _playerX > -0.05f) || (!blockedRight && _playerX < 0.05f))
                _hitFlash = Math.Max(_hitFlash, 0.85f);
        }
        else if (zoneType == 6 && chunkFrac is > 0.38f and < 0.58f && MathF.Abs(_playerX) > 0.58f)
        {
            _hitFlash = Math.Max(_hitFlash, 0.85f);
        }
    }

    private Vector4 GenerateNextSegment(int index)
    {
        _rng ^= _rng << 13;
        _rng ^= _rng >> 17;
        _rng ^= _rng << 5;

        var zone = (int)(_rng % ZoneVariantCount);
        if (zone == _lastZoneType)
            zone = (zone + 1 + (int)((_rng >> 8) % (ZoneVariantCount - 1))) % ZoneVariantCount;
        _lastZoneType = zone;

        var laneSign = ((_rng >> 12) & 1u) == 0u ? -1f : 1f;
        var laneMag = 0.35f + ((_rng >> 16) & 255u) / 255f * 0.45f;
        var offset = laneSign * laneMag;
        var phaseSeed = ((_rng >> 24) & 255u) / 255f;
        var gemFlag = (index % 2 == 0) ? 1f : 0f;

        return new Vector4(zone, offset, phaseSeed, gemFlag);
    }
}
