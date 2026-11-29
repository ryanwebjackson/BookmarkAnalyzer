using NUnit.Framework;

namespace DataPersistence.Tests
{
    [TestFixture]
    public class DummyFailingTests
    {
        [Test]
        public void ThisTestAlwaysFails()
        {
            Assert.Fail("Intentional failure to verify that AppVeyor reports failing tests and fails the build.");
        }
    }
}
