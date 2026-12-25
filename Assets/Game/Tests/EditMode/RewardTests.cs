using NUnit.Framework;
namespace ValleyRail.Tests
{
    /// <summary>The earnings milestones that get a banner: 1, 2.5 and 5 of each power of ten from $100,000.</summary>
    public class RewardTests
    {
        [Test]
        public void EarningsMilestonesClimbOneTwoAndAHalfFive()
        {
            Assert.That(GameBootstrap.EarningsMilestone(0), Is.Zero);
            Assert.That(GameBootstrap.EarningsMilestone(99999), Is.Zero, "nothing before $100,000");
            Assert.That(GameBootstrap.EarningsMilestone(100000), Is.EqualTo(100000));
            Assert.That(GameBootstrap.EarningsMilestone(249999), Is.EqualTo(100000));
            Assert.That(GameBootstrap.EarningsMilestone(250000), Is.EqualTo(250000));
            Assert.That(GameBootstrap.EarningsMilestone(999999), Is.EqualTo(500000));
            Assert.That(GameBootstrap.EarningsMilestone(1000000), Is.EqualTo(1000000));
            Assert.That(GameBootstrap.EarningsMilestone(7000000), Is.EqualTo(5000000));
            Assert.That(GameBootstrap.EarningsMilestone(long.MaxValue), Is.GreaterThan(0), "no overflow however rich");
        }
    }
}
