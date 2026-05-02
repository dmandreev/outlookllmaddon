using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using AdvDec.MailSage.Services;

namespace AdvDec.MailSage.Tests
{
    [TestClass]
    public class AddInLoggerTests
    {
        private string _logFilePath;

        [TestInitialize]
        public void TestInitialize()
        {
            _logFilePath = Path.Combine(Path.GetTempPath(), "MailSage.log");
            try
            {
                if (File.Exists(_logFilePath))
                {
                    File.Delete(_logFilePath);
                }
            }
            catch
            {
                // Best effort
            }
        }

        [TestCleanup]
        public void TestCleanup()
        {
            try
            {
                if (File.Exists(_logFilePath))
                {
                    File.Delete(_logFilePath);
                }
            }
            catch
            {
                // Best effort cleanup
            }
        }

        [TestMethod]
        public void Info_WritesToLogFile()
        {
            const string message = "TestInfoMessage_42";
            AddInLogger.Info(message);

            Assert.IsTrue(File.Exists(_logFilePath));
            string content = File.ReadAllText(_logFilePath);
            Assert.IsTrue(content.Contains(message));
            Assert.IsTrue(content.Contains("INFO"));
        }

        [TestMethod]
        public void Warn_WritesWarningToLogFile()
        {
            const string message = "TestWarnMessage_42";
            AddInLogger.Warn(message);

            string content = File.ReadAllText(_logFilePath);
            Assert.IsTrue(content.Contains(message));
            Assert.IsTrue(content.Contains("WARN"));
        }

        [TestMethod]
        public void Error_WritesErrorToLogFile()
        {
            const string message = "TestErrorMessage_42";
            AddInLogger.Error(message);

            string content = File.ReadAllText(_logFilePath);
            Assert.IsTrue(content.Contains(message));
            Assert.IsTrue(content.Contains("ERROR"));
        }

        [TestMethod]
        public void Error_WithException_WritesExceptionDetailsToLogFile()
        {
            const string message = "TestExceptionMessage_42";
            Exception ex = new InvalidOperationException("Inner exception detail");
            AddInLogger.Error(message, ex);

            string content = File.ReadAllText(_logFilePath);
            Assert.IsTrue(content.Contains(message));
            Assert.IsTrue(content.Contains("InvalidOperationException"));
            Assert.IsTrue(content.Contains("Inner exception detail"));
        }
    }
}
