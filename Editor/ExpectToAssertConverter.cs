using System.Text.RegularExpressions;

/// <summary>
/// Utility class for converting Expect() syntax to NUnit Assert statements
/// </summary>
public static class ExpectToAssertConverter
{
    /// <summary>
    /// Convert: Expect(method()).Return(value) => Assert.AreEqual(value, method())
    /// </summary>
    public static string ConvertExpectToAssert(string line)
    {
        var match = Regex.Match(line, @"Expect\((.*?)\)\.Return\((.*?)\);");
        if (match.Success)
        {
            string actualCall = match.Groups[1].Value;
            string expectedValue = match.Groups[2].Value;
            string indent = line.Substring(0, line.IndexOf("Expect"));
            return $"{indent}Assert.AreEqual({expectedValue}, {actualCall});";
        }
        return line;
    }

    /// <summary>
    /// Convert: Expect(method()).IsTrue() => Assert.IsTrue(method())
    /// Convert: Expect(method()).IsFalse() => Assert.IsFalse(method())
    /// </summary>
    public static string ConvertExpectToBoolAssert(string line, bool expectedValue)
    {
        var pattern = expectedValue ? @"Expect\((.*?)\)\.IsTrue\(\);" : @"Expect\((.*?)\)\.IsFalse\(\);";
        var match = Regex.Match(line, pattern);
        if (match.Success)
        {
            string actualCall = match.Groups[1].Value;
            string indent = line.Substring(0, line.IndexOf("Expect"));
            string assertMethod = expectedValue ? "IsTrue" : "IsFalse";
            return $"{indent}Assert.{assertMethod}({actualCall});";
        }
        return line;
    }

    /// <summary>
    /// Convert: Expect(method()).IsNotNull() => Assert.IsNotNull(method())
    /// </summary>
    public static string ConvertExpectToNotNullAssert(string line)
    {
        var match = Regex.Match(line, @"Expect\((.*?)\)\.IsNotNull\(\);");
        if (match.Success)
        {
            string actualCall = match.Groups[1].Value;
            string indent = line.Substring(0, line.IndexOf("Expect"));
            return $"{indent}Assert.IsNotNull({actualCall});";
        }
        return line;
    }

    /// <summary>
    /// Convert: Expect(method()).IsNull() => Assert.IsNull(method())
    /// </summary>
    public static string ConvertExpectToNullAssert(string line)
    {
        var match = Regex.Match(line, @"Expect\((.*?)\)\.IsNull\(\);");
        if (match.Success)
        {
            string actualCall = match.Groups[1].Value;
            string indent = line.Substring(0, line.IndexOf("Expect"));
            return $"{indent}Assert.IsNull({actualCall});";
        }
        return line;
    }
}
