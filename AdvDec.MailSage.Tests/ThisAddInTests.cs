using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace AdvDec.MailSage.Tests
{
    /// <summary>
    /// Sample unit tests for the MailSage add-in.
    /// </summary>
    /// <remarks>
    /// To keep tests fast and isolated from Outlook, abstract any Office interop
    /// dependencies behind interfaces and inject them into your business logic.
    /// </remarks>
    [TestClass]
    public class ThisAddInTests
    {
        [TestMethod]
        public void Placeholder_Test_Passes()
        {
            // Arrange
            const bool expected = true;

            // Act
            bool actual = expected;

            // Assert
            Assert.IsTrue(actual);
        }
    }
}
