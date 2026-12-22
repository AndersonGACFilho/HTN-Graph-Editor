namespace HtnGraph.Demo.Tests
{
    using HtnGraph.Demo.Mechanics;
    using HtnGraph.Demo.Robots;
    using NUnit.Framework;

    /// <summary>Tests of the coin reservations.</summary>
    public class CoinFieldReservationTests
    {
        private readonly DemoTestObjects _objects = new DemoTestObjects();

        /// <summary>Destroys the test objects.</summary>
        [TearDown]
        public void TearDown()
        {
            _objects.DestroyAll();
        }

        /// <summary>A coin one robot holds cannot be reserved by another.</summary>
        [Test]
        public void TryReserve_HeldByOther_ReturnsFalse()
        {
            var (field, coin) = Field();
            field.TryReserve(coin, _objects.Add<RobotSocial>("Robot A").gameObject, 0f);

            Assert.That(field.TryReserve(coin, _objects.Add<RobotSocial>("Robot B").gameObject, 1f), Is.False);
        }

        /// <summary>An expired lease frees the coin.</summary>
        [Test]
        public void IsFreeFor_AfterLeaseExpires_ReturnsTrue()
        {
            var (field, coin) = Field();
            field.TryReserve(coin, _objects.Add<RobotSocial>("Robot A").gameObject, 0f);

            Assert.That(field.IsFreeFor(coin, _objects.Add<RobotSocial>("Robot B").gameObject, 60f), Is.True);
        }

        /// <summary>Releasing frees the coin.</summary>
        [Test]
        public void Release_HeldCoin_FreesIt()
        {
            var (field, coin) = Field();
            var robot = _objects.Add<RobotSocial>("Robot A").gameObject;
            field.TryReserve(coin, robot, 0f);
            field.Release(robot);

            Assert.That(field.IsFreeFor(coin, _objects.Add<RobotSocial>("Robot B").gameObject, 1f), Is.True);
        }

        /// <summary>The coin another robot holds is not counted as free.</summary>
        [Test]
        public void FreeCount_OneOfOneHeldByOther_ReturnsZero()
        {
            var (field, coin) = Field();
            field.TryReserve(coin, _objects.Add<RobotSocial>("Robot A").gameObject, 0f);

            Assert.That(field.FreeCount(_objects.Add<RobotSocial>("Robot B").gameObject, 1f), Is.EqualTo(0));
        }

        private (CoinField Field, Coin Coin) Field()
        {
            var field = _objects.Add<CoinField>("Coins");
            var coin = _objects.Add<Coin>("Coin");
            field.Add(coin);
            return (field, coin);
        }
    }
}
