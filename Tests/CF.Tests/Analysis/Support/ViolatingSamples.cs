namespace CF.Tests.Analysis.Support;

/// <summary>
/// Code written to break the product's rules, one sample for each family of what the compiler says: the access a class and
/// a method really have, what a switch switches on, what a comparison with null compares, what a member reached through
/// this is, and what a name refers to.
/// </summary>
internal static class ViolatingSamples
{
    /// <summary>Methods with the access of the type they are in, a class with no access written, a partial class.</summary>
    public static string Access { get; } = """
        using System;

        namespace Sample;

        internal class Holder
        {
            protected void Hidden()
            {
            }

            internal int Open()
            {
                return 1;
            }
        }

        public class Documented
        {
            public int Count { get; set; }

            public void Run(int first)
            {
            }

            /// <summary>Half documented: no parameter is described.</summary>
            public void Half(int first)
            {
            }
        }

        partial class Split
        {
            void Left()
            {
            }
        }

        partial class Split
        {
        }
        """;

    /// <summary>Switches on a string, a boolean, a char, an enum, an integer and a nullable integer; comparisons with null; accesses through this.</summary>
    public static string Constructs { get; } = """
        using System;
        using System.Collections.Generic;

        namespace Sample;

        public static class Twice
        {
            public static int Double(this Checks self)
            {
                return 2;
            }
        }

        public class Checks
        {
            private int _value;
            private string _text;
            private int? _number;

            public int Items { get; set; }

            public event EventHandler Changed;

            public int Choose(string word, bool flag, char letter, DayOfWeek day, int number, int? maybe)
            {
                switch(word)
                {
                    case "a":
                        return 1;
                    default:
                        break;
                }

                switch(flag)
                {
                    case true:
                        return 2;
                    default:
                        break;
                }

                switch(letter)
                {
                    case 'a':
                        return 3;
                    default:
                        break;
                }

                switch(day)
                {
                    case DayOfWeek.Monday:
                        return 4;
                    default:
                        break;
                }

                switch(number)
                {
                    case 1:
                        return 5;
                    default:
                        break;
                }

                switch(maybe)
                {
                    case 1:
                        return 6;
                    default:
                        break;
                }

                if(_number == null)
                    return 7;

                if(null != _text)
                    return 8;

                if(word == null)
                    return 9;

                if(this == null)
                    return 10;

                this.Changed += null;

                return this._value + this.Items + this.Compute() + this.Double();
            }

            private int Compute<T>()
            {
                if(typeof(T) == null)
                    return 0;

                return 1;
            }
        }
        """;

    /// <summary>A name through an alias, calls with type arguments and with passed parameters, the use of System.Tuple, tuples written on one line, the .NET name of a type.</summary>
    public static string Uses { get; } = """
        using System;
        using System.Collections.Generic;
        using System.IO;
        using System.Linq;
        using Alias = System.Collections.Generic.Dictionary<string, int>;
        using Clock = System.DateTime;

        namespace Sample;

        public class Uses
        {
            public void Run(string text, List<string> names)
            {
                var now = Clock.Now;
                var other = DateTime.Now;
                var map = new Dictionary<string, int>();
                var aliased = new Alias();
                var set = new HashSet<string>(new string[] { "a" });
                var part = text.Substring(1);
                var pieces = text.Split(',');
                var exists = File.Exists("a");
                var pair = System.Tuple.Create(1, 2);
                (int, string) first = (1, "a"); (int, string) second = (2, "b"); var third = (3, "c");
                var big = 5u;
                Int32 old = 1;
                var longer = names.Where(n => n.Length > 1).ToList();
                var generic = Pick<string, int>("a", 1);
            }

            private static T Pick<T, U>(T value, U other)
            {
                return value;
            }
        }
        """;

    /// <summary>Statements on their own, with no type around them.</summary>
    public static string Statements { get; } = """
        var now = System.DateTime.Now;
        var text = "a";

        if(text.Length > 1)
        {
            text = text.Substring(1);
        }
        """;

    /// <summary>A statement that lacks its last semicolon: a file cannot be read, a script can.</summary>
    public static string ScriptOnly { get; } = "var now = System.DateTime.Now; System.Console.WriteLine(now)";
}