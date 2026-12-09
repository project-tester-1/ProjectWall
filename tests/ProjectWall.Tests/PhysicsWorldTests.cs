using ProjectWall.Core.Physics;
using Xunit;

namespace ProjectWall.Tests;

public class PhysicsWorldTests
{
    [Fact]
    public void ParticlesStayWithinMonitorBoundsAndDeflectOffColliders()
    {
        var world = new DesktopPhysicsWorld(particleCount: 24);
        var centerBox = new ColliderRect(400, 300, 700, 500, IsIcon: false);
        world.UpdateColliders([centerBox]);

        for (var i = 0; i < 60; i++)
            world.Step(1f / 30f, 1920, 1080);

        foreach (ref readonly var p in world.Particles)
        {
            Assert.InRange(p.X, 0f, 1920f);
            Assert.InRange(p.Y, -20f, 1080f + 20f);

            var insideBox = p.X > centerBox.Left && p.X < centerBox.Right &&
                            p.Y > centerBox.Top && p.Y < centerBox.Bottom;
            Assert.False(insideBox);
        }
    }
}
