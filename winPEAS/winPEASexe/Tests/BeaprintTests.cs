using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using winPEAS.Helpers;

namespace winPEAS.Tests
{
    [TestClass]
    [DoNotParallelize]
    public class BeaprintTests
    {
        private static string Capture(Action print, string newLine)
        {
            TextWriter original = Console.Out;
            using (var writer = new StringWriter())
            {
                writer.NewLine = newLine;
                try
                {
                    Console.SetOut(writer);
                    print();
                    return writer.ToString();
                }
                finally
                {
                    Console.SetOut(original);
                }
            }
        }

        [TestMethod]
        public void NoColorPrint_PreservesEmptyColorAnsiPrintOutput()
        {
            string[] messages =
            {
                "", " \t\r\n\u00a0\u2003", "    padded message  ",
                "first\nsecond", "first\r\nsecond\r\n", "\nline\n\n",
                "    C:\\Program Files\\app\\settings.ini: unknown / access denied",
                "Unicode: \u00e9\u4e2d\ud83d\udd12; literal ANSI: \x1b[31mred\x1b[0m",
                new string('x', 65536),
                string.Join("\n", new string[1024]) + "last\n"
            };

            foreach (string newLine in new[] { "\n", "\r\n" })
            {
                foreach (string message in messages)
                {
                    string expected = Capture(() => Beaprint.AnsiPrint(
                        message, new Dictionary<string, string>()), newLine);
                    string actual = Capture(() => Beaprint.NoColorPrint(message), newLine);
                    Assert.AreEqual(expected, actual);
                }
            }
        }

        [TestMethod]
        public void NoColorPrint_PreservesBlankLinesAndCarriageReturns()
        {
            Assert.AreEqual("", Capture(() => Beaprint.NoColorPrint(" \r\n\t"), "\r\n"));
            Assert.AreEqual("\r\n  line\r\r\n\r\n",
                Capture(() => Beaprint.NoColorPrint("\n  line\r\n"), "\r\n"));
        }

        [TestMethod]
        public void NoColorPrint_IsUnaffectedByOtherColorMaps()
        {
            const string message = "report line";
            var colors = new Dictionary<string, string> { { "report", "\x1b[31m" } };
            string expected = Capture(() => Beaprint.NoColorPrint(message), "\n");
            Capture(() => Beaprint.AnsiPrint(message, colors), "\n");
            Assert.AreEqual(message + "\n", expected);
            Assert.AreEqual(expected, Capture(() => Beaprint.NoColorPrint(message), "\n"));
        }

        [TestMethod]
        public void NoColorPrint_PreservesNullAndWriterErrors()
        {
            Assert.ThrowsException<NullReferenceException>(() =>
                Capture(() => Beaprint.NoColorPrint(null), "\n"));

            TextWriter original = Console.Out;
            using (var writer = new FailingWriter())
            {
                try
                {
                    Console.SetOut(writer);
                    Assert.ThrowsException<IOException>(() => Beaprint.NoColorPrint("message"));
                }
                finally
                {
                    Console.SetOut(original);
                }
            }
        }

        private sealed class FailingWriter : StringWriter
        {
            public override void WriteLine(string value)
            {
                throw new IOException("Synthetic output failure");
            }
        }
    }
}
