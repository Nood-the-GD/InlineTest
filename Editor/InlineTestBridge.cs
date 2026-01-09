#if UNITY_EDITOR
using System;
using System.Collections.Generic;

namespace InlineTest
{
    /// <summary>
    /// Marks a method as a test method for inline testing.
    /// Will be converted to [Test] in generated test files.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public class TestAttribute : Attribute { }

    /// <summary>
    /// Provides test case data for parameterized tests.
    /// Will be converted to [TestCase] in generated test files.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public class TestCaseAttribute : Attribute
    {
        public object[] Arguments { get; }

        public TestCaseAttribute(params object[] arguments)
        {
            Arguments = arguments;
        }
    }

    /// <summary>
    /// Marks a method to run before each test.
    /// Will be converted to [SetUp] in generated test files.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public class SetUpAttribute : Attribute { }

    /// <summary>
    /// Marks a method to run after each test.
    /// Will be converted to [TearDown] in generated test files.
    /// </summary>
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
    public class TearDownAttribute : Attribute { }

    /// <summary>
    /// Bridge class for writing inline tests in runtime code without referencing test assemblies.
    /// Use Expect([MethodName]).Return(expectedValue) syntax in your inline tests.
    /// </summary>
    public static class InlineTestBridge
    {
        private static List<TestExpectation> expectations = new List<TestExpectation>();

        public static ExpectationBuilder<T> Expect<T>(T actualValue)
        {
            return new ExpectationBuilder<T>(actualValue);
        }

        public static void ClearExpectations()
        {
            expectations.Clear();
        }

        public static List<TestExpectation> GetExpectations()
        {
            return new List<TestExpectation>(expectations);
        }

        internal static void RecordExpectation(TestExpectation expectation)
        {
            expectations.Add(expectation);
        }
    }

    public class ExpectationBuilder<T>
    {
        private readonly T actualValue;
        private string methodCall;

        public ExpectationBuilder(T actualValue)
        {
            this.actualValue = actualValue;
        }

        public ExpectationBuilder<T> WithMethodCall(string call)
        {
            this.methodCall = call;
            return this;
        }

        public void Return(T expectedValue)
        {
            var expectation = new TestExpectation
            {
                ExpectedValue = expectedValue?.ToString(),
                ActualValue = actualValue?.ToString(),
                MethodCall = methodCall,
                Passed = EqualityComparer<T>.Default.Equals(actualValue, expectedValue)
            };
            InlineTestBridge.RecordExpectation(expectation);
        }

        public void IsTrue()
        {
            if (typeof(T) == typeof(bool))
            {
                Return((T)(object)true);
            }
        }

        public void IsFalse()
        {
            if (typeof(T) == typeof(bool))
            {
                Return((T)(object)false);
            }
        }

        public void Is(T expectedValue)
        {
            Return(expectedValue);
        }

        public void IsNull()
        {
            var expectation = new TestExpectation
            {
                ExpectedValue = "null",
                ActualValue = actualValue?.ToString() ?? "null",
                MethodCall = methodCall,
                Passed = actualValue == null
            };
            InlineTestBridge.RecordExpectation(expectation);
        }

        public void IsNotNull()
        {
            var expectation = new TestExpectation
            {
                ExpectedValue = "not null",
                ActualValue = actualValue?.ToString() ?? "null",
                MethodCall = methodCall,
                Passed = actualValue != null
            };
            InlineTestBridge.RecordExpectation(expectation);
        }
    }

    public class TestExpectation
    {
        public string ExpectedValue { get; set; }
        public string ActualValue { get; set; }
        public string MethodCall { get; set; }
        public bool Passed { get; set; }
    }
}
#endif
