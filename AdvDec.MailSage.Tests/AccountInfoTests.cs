using Microsoft.VisualStudio.TestTools.UnitTesting;
using AdvDec.MailSage.Services;

namespace AdvDec.MailSage.Tests
{
    [TestClass]
    public class AccountInfoTests
    {
        [TestMethod]
        public void Constructor_SetsProperties()
        {
            var info = new AccountInfo("test@example.com", "Test User");
            Assert.AreEqual("test@example.com", info.SmtpAddress);
            Assert.AreEqual("Test User", info.DisplayName);
        }
    }
}
