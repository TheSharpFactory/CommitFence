using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using CF.Core.Ports;
using CF.Core.Texts;
using CF.Tests.Review.Support;
using Xunit;

namespace CF.Tests.Review;

/// <summary>
/// A review without a build on real git and the real program: the rules that need to know what the code means are judged
/// on the lines the change touches, from each changed file alone. These start git and the program, and no build.
/// </summary>
public sealed class QuickMeaningReviewTests
{
    private static string ExamplePath { get; } = "src/Example.cs";

    private static string TupleFree { get; } = """
        namespace Demo;

        public class Pair
        {
            public int First()
            {
                return 1;
            }
        }
        """;

    private static string TupleAdded { get; } = """
        namespace Demo;

        public class Pair
        {
            public int First()
            {
                return 1;
            }

            public object Make()
            {
                return System.Tuple.Create(1, 2);
            }
        }
        """;

    private static string TupleKnownAndOneMore { get; } = """
        namespace Demo;

        public class Pair
        {
            public object Make()
            {
                return System.Tuple.Create(1, 2);
            }

            public int Second()
            {
                return 2;
            }
        }
        """;

    private static string TupleKnown { get; } = """
        namespace Demo;

        public class Pair
        {
            public object Make()
            {
                return System.Tuple.Create(1, 2);
            }
        }
        """;

    private static string Clock { get; } = """
        using Clock = System.DateTime;

        namespace Demo;

        public class Stamp
        {
            public int Now { get; set; }

            public object Read()
            {
                var now = Clock.Now;

                return now;
            }

            public int Own()
            {
                return Now;
            }
        }
        """;

    private static string Unresolved { get; } = """
        namespace Demo;

        public class Caller
        {
            public void Go()
            {
                Other.Thing.Run();
            }
        }
        """;

    private static string ConstUsedElsewhere { get; } = """
        namespace Demo;

        public class Names
        {
            public const string Route = "orders";
        }
        """;

    private static string ModeWithoutConst { get; } = """
        namespace Demo;

        public sealed class Mode
        {
            public string Read()
            {
                return "all_lower";
            }
        }
        """;

    private static string ModeReturnsPrivateConst { get; } = """
        namespace Demo;

        public sealed class Mode
        {
            private const string AllLower = "all_lower";

            public string Read()
            {
                return AllLower;
            }
        }
        """;

    // each const field says in its name what one file tells of it: not needed, needed, or not known
    private static string EveryKindOfConst { get; } = """
        using System.ComponentModel;

        namespace Demo;

        public class Limits
        {
            private const int FreeReturned = 1;
            const int FreeImplicit = 2;
            private const int FreeFeed = 3;
            private const int FreeHolder = FreeFeed + 1;

            private const int NeededLabel = 11;
            private const int NeededAttribute = 12;
            private const int NeededPattern = 13;
            private const int NeededDefault = 14;
            private const int NeededLocal = 15;
            private const int NeededFeed = 16;
            private const int NeededHolder = NeededFeed + 1;
            public const int NeededPublic = 18;

            private const int UnknownFeed = 21;
            public const int UnknownPublic = UnknownFeed + 1;
            internal const int UnknownInternal = 23;
            private const int UnknownSwitchedOff = 24;

            [DefaultValue(NeededAttribute)]
            public int Read(int value, int other = NeededDefault)
            {
                const int Doubled = NeededLocal * 2;

                switch(value)
                {
                    case NeededLabel:
                    case NeededHolder:
                    case NeededPublic:
                        return FreeReturned;
        #if OTHER_PLATFORM
                    case UnknownSwitchedOff:
                        return 0;
        #endif
                }

                if(value is NeededPattern)
                    return FreeImplicit;

                return other + Doubled + FreeHolder + UnknownSwitchedOff + Inner.FreeInner;
            }

            private static class Inner
            {
                public const int FreeInner = 31;
            }
        }

        public partial class Split
        {
            private const int UnknownPartial = 41;
        }
        """;

    // a constant of type int goes where a value of type int does not: each Needed one would not compile as a property
    private static string ConstsThatAreConverted { get; } = """
        namespace Demo;

        public enum Level
        {
            Low
        }

        public class Converted
        {
            private const int NeededReturned = 1;
            private const int NeededInSum = 2;
            private const int NeededQualified = 3;
            private const int NeededNullable = 4;
            private const int NeededZero = 0;
            private const int NeededArgument = 6;
            private const int NeededOperand = 7;
            private const int NeededAdded = 8;
            private const int NeededNarrowed = 9;
            private const byte FreeNarrow = NeededNarrowed;

            private const int FreeWidened = 11;
            private const int FreeWidenedSum = 12;
            private const int FreeCast = 13;
            private const int FreeCompared = 14;
            private const int FreeShift = 15;
            private const int FreeNamed = 16;
            private const int FreeText = 17;

            public byte Returned() => NeededReturned;
            public byte InSum() => (NeededInSum + 1);
            public byte Qualified() => Converted.NeededQualified;
            public byte? Nullable() => NeededNullable;
            public Level Zero() => NeededZero;
            public byte Argument() => Same(NeededArgument);
            public uint Operand(uint value) => value + NeededOperand;
            public byte Narrow() => FreeNarrow;

            public long Widened() => FreeWidened;
            public long WidenedSum() => FreeWidenedSum + 1;
            public byte Cast() => (byte)FreeCast;
            public byte Compared(int value) => value == FreeCompared ? (byte)1 : (byte)2;
            public string Named() => nameof(FreeNamed);

            public byte Changed(byte value, string text)
            {
                value += NeededAdded;
                value <<= FreeShift;
                text += FreeText;

                return text.Length > 0 ? value : (byte)0;
            }

            private static byte Same(byte value) => value;
        }
        """;

    // what each Unseen one converts to is written in the other file, and there each would not compile as a property
    private static string ConstsGivenToAnotherFile { get; } = """
        namespace Demo;

        public class Caller : OtherBase
        {
            private const int UnseenArgument = 1;
            private const int UnseenSum = 2;
            private const int UnseenFeed = 3;
            private const int UnseenHolder = UnseenFeed + 1;
            private const int UnseenBase = 5;
            private const int UnseenAssigned = 6;
            private const int UnseenInitialized = 6;
            private const int UnseenOperand = 7;
            private const int UnseenZero = 0;
            private const int UnseenNullable = 0;
            private const int UnseenLambda = 0;
            private const int UnseenLambdaArgument = 8;
            private const int UnseenBranch = 0;
            private const int UnseenValue = OtherFile.Prefix + 4;
            private const int UnseenValueSum = OtherFile.Prefix + 4;
            private const int UnseenValueArgument = OtherFile.Prefix + 4;
            private const int UnseenValueOperand = OtherFile.Prefix + 4;
            private const int UnseenValueBranch = OtherFile.Prefix + 4;
            private const int UnseenValueBesideByte = OtherFile.Prefix + 4;
            private const int UnseenValueTested = OtherFile.Prefix + 4;
            private const int UnseenCondition = 9;
            private const int UnseenGuard = 9;
            private const int NeededLabel = 10;
            private const int NeededAlignment = 10;

            private const int FreeReturned = 11;
            private const int FreeWidened = 12;
            private const int FreeCast = 13;
            private const int FreeInside = 14;
            private const int FreeNamed = 15;
            private const string FreeText = "text";
            private const int FreeLambda = 16;
            private const int FreeBranch = 17;
            private const int FreeInterpolated = 18;
            private const int FreeValue = OtherFile.Prefix + 4;
            private const int FreeValueWidened = OtherFile.Prefix + 4;
            private const int FreeValueCast = OtherFile.Prefix + 4;
            private const int FreeValueInside = OtherFile.Prefix + 4;
            private const int FreeValueBranch = OtherFile.Prefix + 4;
            private const int FreeValueChosen = OtherFile.Prefix + 4;
            private const int FreeValueCalled = OtherFile.Prefix + 4;
            private const int FreeCondition = 19;
            private const int FreeBesideElement = 20;

            public Caller() : base(UnseenBase)
            {
            }

            public int Returned() => FreeReturned;
            public long Widened() => FreeWidened;
            public OtherLevel Zero() => UnseenZero;
            public byte Value() => UnseenValue;
            public byte ValueSum() => (UnseenValueSum + 1);
            public ulong ValueOperand(ulong value) => value + UnseenValueOperand;
            public byte ValueBranch() => true ? UnseenValueBranch : 0;
            public byte ValueBesideByte() => (false ? (byte)0 : UnseenValueBesideByte);
            public byte ValueTested() => UnseenValueTested > 0 ? 1 : 2;
            public byte Condition() => OtherFile.IsWide ? UnseenCondition : 0;
            public byte Guard() => (UnseenGuard > 0 && OtherFile.IsWide) ? 1 : 2;
            public int ValueReturned() => FreeValue;
            public long ValueWidened() => FreeValueWidened;
            public byte ValueCast() => (byte)FreeValueCast;
            public int ValuePlain() => true ? FreeValueBranch : 0;
            public int ConditionPlain() => OtherFile.IsWide ? FreeCondition : 0;
            public string Aligned(string name) => $"{name,NeededAlignment}{FreeInterpolated}";

            public OtherLevel? Nullable()
            {
                return UnseenNullable;
            }

            public OtherFile Make()
            {
                return new OtherFile { Size = UnseenInitialized };
            }

            public void Go(OtherFile other, int value)
            {
                other.Take(UnseenArgument);
                other.Take((UnseenSum + 1));
                other.Take(UnseenHolder);
                other.Take(NeededLabel);
                other.Size = UnseenAssigned;
                other.Add(other.Total + UnseenOperand);

                other.Take((byte)FreeCast);
                other.Write(value + FreeInside);
                other.Write(nameof(FreeNamed));
                other.Write(FreeText);
                other.Take(UnseenValueArgument);
                other.Write(value + FreeValueInside);
                other.Write(value > 0 ? FreeValueChosen : 0);
                other.Write(OtherFile.IsOn() ? FreeValueCalled : 0);
                other.Write(FreeBesideElement + (new int[1])[0]);

                System.Func<OtherLevel> level = () => UnseenLambda;
                System.Func<int> number = () => FreeLambda;
                var chosen = value > 0 ? UnseenBranch : other.Level;
                var plain = value > 0 ? FreeBranch : value;

                other.Use(() => UnseenLambdaArgument);
                other.Write(new object[] { level, number, chosen, plain });

                switch(value)
                {
                    case NeededLabel:
                        break;
                }
            }
        }
        """;

    private static string OtherFile { get; } = """
        namespace Demo;

        public enum OtherLevel
        {
            Low
        }

        public class OtherBase
        {
            public OtherBase(byte value)
            {
            }
        }

        public class OtherFile
        {
            public const int Prefix = 4;
            public const bool IsWide = true;

            public byte Size { get; set; }
            public ulong Total { get; set; }
            public OtherLevel Level { get; set; }

            public static bool IsOn() => true;

            public void Take(byte value)
            {
            }

            public void Add(ulong value)
            {
            }

            public void Use(System.Func<byte> make)
            {
            }

            public void Write(object value)
            {
            }
        }
        """;

    // a type with the file modifier is reached from this file alone, in every part of it; any other internal type is not
    private static string ConstsOfFileLocalTypes { get; } = """
        namespace Demo;

        public class Reader
        {
            public int Read() => Local.FreeInternal + Local.Inner.FreeNested + Parts.FreePartial + Shared.UnknownShared;
            public int Labelled(int value)
            {
                switch(value)
                {
                    case Local.NeededLabel:
                        return 1;
                }

                return 0;
            }
        }

        file static class Local
        {
            internal const int FreeInternal = 1;
            internal const int NeededLabel = 2;

            internal static partial class Inner
            {
                public const int FreeNested = 3;
            }
        }

        file static partial class Parts
        {
            internal const int FreePartial = 4;
        }

        internal static class Shared
        {
            internal const int UnknownShared = 5;
        }

        internal static partial class Split
        {
            private const int UnknownPartial = 6;
        }
        """;

    // code that is switched off protects only the const fields it names, and names in a comment or a text are not names
    private static string ConstsBesideSwitchedOffCode { get; } = """"
        namespace Demo;

        public class Buffers
        {
            private const int FreeSize = 1;
            private const int FreeInComment = 2;
            private const int FreeInDocumentation = 3;
            private const int FreeInText = 4;
            private const int FreeInInterpolatedText = 5;

            private const int UnknownSize = 11;
            private const int UnknownEscaped = 12;
            private const int UnknownInterpolated = 13;
            private const int UnknownNested = 14;
            private const int UnknownRaw = 15;
            private const int UnknownElsewhere = 16;

            public int Read() => FreeSize + FreeInComment + FreeInDocumentation + FreeInText + FreeInInterpolatedText;

        #if OTHER_PLATFORM
            private const int BufferFreeSize = 21; // FreeInComment
            /* FreeInComment */
            /// <see cref="FreeInDocumentation"/>
            private const string Text = "FreeInText" + @"FreeInText";

            [System.ComponentModel.DefaultValue(UnknownSize)]
            public string Describe(int value = @UnknownEscaped)
            {
                return $"FreeInInterpolatedText {UnknownInterpolated:X2} {$"{UnknownNested}"}" + $$"""{{UnknownRaw}}""";
            }
        #elif THIRD_PLATFORM
            public byte Other() => UnknownElsewhere;
        #endif
        }
        """";

    private static string ConstNeededByTheLanguage { get; } = /*lang=json,strict*/ """
        {
            "id": "CONST2",
            "language": "csharp",
            "for": "field",
            "severity": "block",
            "title": "No const field the language needs",
            "where": { "isConst": true, "neededAsConstant": true },
            "forbid": true
        }
        """;

    /// <summary>
    /// A staged line that uses System.Tuple is found at that line by the review without a build, with the hook form and
    /// with the staged form.
    /// </summary>
    /// <param name="form">Either <c>hook</c> or <c>staged</c>.</param>
    [Theory]
    [InlineData("hook")]
    [InlineData("staged")]
    public void ALineAddedThatUsesSystemTupleIsFound(string form)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleFree, TupleAdded);

            var review = RunForm(sandbox, repository, form);
            var location = $"{ExamplePath}({ReviewSources.LineOf(TupleAdded, "Tuple.Create")},";

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.True(review.Output.Contains(location, StringComparison.Ordinal), $"Expected a finding at {location}:{Environment.NewLine}{review.Output}");
            Assert.Contains("CR17-3", review.Output, StringComparison.Ordinal);
            Assert.DoesNotContain("CR17-3 was not run", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The same use of System.Tuple on a line the change does not touch is not reported: only the lines of the change are judged.
    /// </summary>
    [Fact]
    public void ALineTheChangeDoesNotTouchIsNotJudged()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleKnown, TupleKnownAndOneMore);

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.DoesNotContain("CR17-3", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A use of DateTime.Now written through an alias is found, and a property of the file's own class that is also called
    /// Now is not.
    /// </summary>
    [Fact]
    public void DateTimeNowIsFoundThroughAnAliasAndNotAsAPropertyOfAnotherClass()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoDateTimeNow, null, Clock);

            var review = RunForm(sandbox, repository, "hook");
            var found = $"{ExamplePath}({ReviewSources.LineOf(Clock, "Clock.Now")},";
            var own = $"{ExamplePath}({ReviewSources.LineOf(Clock, "return Now;")},";

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.True(review.Output.Contains(found, StringComparison.Ordinal), $"Expected a finding at {found}:{Environment.NewLine}{review.Output}");
            Assert.DoesNotContain(own, review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A type that is declared nowhere in the file gives no fact: the review completes, and it is not reported as incomplete.
    /// </summary>
    [Fact]
    public void ANameThatDoesNotResolveIsNotAnError()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, null, Unresolved);

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.DoesNotContain("incomplete", review.Output, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("CR17-3", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// The review makes nothing in the program's data folder and leaves no copy of the index in the repository's git
    /// folder, though it read what the code means.
    /// </summary>
    [Fact]
    public void ReadingWhatTheCodeMeansLeavesNothingInTheDataFolder()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleFree, TupleAdded);

            Assert.False(Directory.Exists(sandbox.DataFolder));

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains("CR17-3", review.Output, StringComparison.Ordinal);

            if(Directory.Exists(sandbox.DataFolder))
                Assert.Empty(Directory.GetFileSystemEntries(sandbox.DataFolder));

            foreach(var path in Directory.EnumerateFiles(Path.Combine(repository.Folder, ".git"), "*", SearchOption.AllDirectories))
            {
                Assert.False(Path.GetFileName(path).StartsWith("commitfence-", StringComparison.Ordinal), "A file of the review was left at " + path);
            }
        }
    }

    /// <summary>
    /// A private const field that is only returned is reported at its line by every review of selected source: nothing outside
    /// the file can need it as a constant. The pushed file is read as git holds it, the others from the working folder.
    /// </summary>
    /// <param name="form">The scope of the review.</param>
    [Theory]
    [InlineData("--files")]
    [InlineData("--unstaged")]
    [InlineData("--staged")]
    [InlineData("pre-commit")]
    [InlineData("pre-push")]
    [InlineData("--base")]
    public void APrivateConstThatIsOnlyReturnedIsFoundInEveryScope(string form)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.FieldNeededAsConstant, ModeWithoutConst, ModeReturnsPrivateConst);

            var review = RunScope(sandbox, repository, form);
            var location = $"{ExamplePath}({ReviewSources.LineOf(ModeReturnsPrivateConst, "private const")},";

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.True(review.Output.Contains(location, StringComparison.Ordinal), $"Expected a finding at {location}:{Environment.NewLine}{review.Output}");
            Assert.Equal(1, RuleHits.Count(review.Output, "CR19-1"));
        }
    }

    /// <summary>
    /// One file answers for each const field what it can prove: a field is needed where the file shows the need, not needed
    /// where no other file can reach it, and not judged by either rule where another file, or code that is switched off, may
    /// need it.
    /// </summary>
    [Fact]
    public void OneFileAnswersOnlyForTheConstFieldsItCanProve()
    {
        AssertFreeAndNeeded(EveryKindOfConst);
    }

    /// <summary>
    /// A const field is needed where only a constant converts to the type the code asks for, also as a part of a larger
    /// constant, and not where any value of its type converts, is cast or is only named. One file and the whole folder
    /// answer the same.
    /// </summary>
    /// <param name="form">The scope of the review.</param>
    [Theory]
    [InlineData("--files")]
    [InlineData("--staged")]
    [InlineData("--all")]
    public void AConstThatOnlyConvertsAsAConstantIsNeeded(string form)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("converted");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.FieldNeededAsConstant, ConstNeededByTheLanguage));
            repository.Commit("base");
            repository.Write(ExamplePath, ConstsThatAreConverted + "\n");
            repository.Git("add", ExamplePath);

            var review = RunScope(sandbox, repository, form);

            Assert.Equal(ConstLines(ConstsThatAreConverted, "Free"), FoundLines(review.Output, "CR19-1"));
            Assert.Equal(ConstLines(ConstsThatAreConverted, "Needed"), FoundLines(review.Output, "CONST2"));
        }
    }

    /// <summary>
    /// A const field given to a method, a constructor, a property or a type of another file is judged by neither rule when
    /// that file is not read, for only a constant may convert to what it asks for. Neither is one whose own value is made in
    /// that file, where its type alone does not convert. The whole folder reads the other file and finds the field needed. A
    /// field whose use the file shows whole is reported either way.
    /// </summary>
    /// <param name="form">The scope of the review.</param>
    /// <param name="unseen">Whether the rule for needed fields finds the ones another file decides.</param>
    [Theory]
    [InlineData("--files", false)]
    [InlineData("--staged", false)]
    [InlineData("--all", true)]
    public void AConstGivenToAnotherFileIsNotJudgedWithoutThatFile(string form, bool unseen)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("unseen");

            repository.WriteProject(ReviewSources.Settings(ReviewSources.FieldNeededAsConstant, ConstNeededByTheLanguage));
            repository.Write("src/OtherFile.cs", OtherFile + "\n");
            repository.Commit("base");
            repository.Write(ExamplePath, ConstsGivenToAnotherFile + "\n");
            repository.Git("add", ExamplePath);

            var review = RunScope(sandbox, repository, form);
            var needed = ConstLines(ConstsGivenToAnotherFile, "Needed");

            if(unseen)
                needed.InsertRange(0, ConstLines(ConstsGivenToAnotherFile, "Unseen"));

            Assert.Equal(ConstLines(ConstsGivenToAnotherFile, "Free"), FoundLines(review.Output, "CR19-1"));
            Assert.Equal(needed, FoundLines(review.Output, "CONST2"));
        }
    }

    /// <summary>
    /// A const field of a file-local type is judged by its own file, whatever its access and the parts of the type. One of an
    /// internal type another file reaches, or of a type with parts in other files, is not.
    /// </summary>
    [Fact]
    public void AConstOfAFileLocalTypeIsJudgedByItsFile()
    {
        AssertFreeAndNeeded(ConstsOfFileLocalTypes);
    }

    /// <summary>
    /// Code that is switched off keeps a const field from being judged only where it names that field, also with an escape or
    /// inside an interpolated string. A longer name, a comment and a text do not.
    /// </summary>
    [Fact]
    public void OnlyANameInSwitchedOffCodeKeepsAConstFromBeingJudged()
    {
        var review = AssertFreeAndNeeded(ConstsBesideSwitchedOffCode);

        Assert.Contains("code switched by a symbol may not have been judged", review.Output, StringComparison.Ordinal);
    }

    /// <summary>
    /// A public const that nothing in its own file needs may be needed as a constant by another file, so one file does not
    /// tell and the const is not reported.
    /// </summary>
    [Fact]
    public void APublicConstThatAnotherFileMayNeedIsNotReported()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.FieldNeededAsConstant, null, ConstUsedElsewhere);

            var review = RunForm(sandbox, repository, "hook");

            Assert.True(review.ExitCode == 0, $"Expected the review to pass, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.DoesNotContain("CR19-1", review.Output, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// A review of named files without a build judges the whole of each file against the rules that need meaning.
    /// </summary>
    [Fact]
    public void NamedFilesAreJudgedForTheirMeaningWholeAndWithoutABuild()
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleKnown, TupleKnownAndOneMore);

            var review = sandbox.RunProgram(repository.Folder, "review", "--files", ExamplePath, "--quick");
            var location = $"{ExamplePath}({ReviewSources.LineOf(TupleKnownAndOneMore, "Tuple.Create")},";

            Assert.True(review.ExitCode == 1, $"Expected the review to block, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.True(review.Output.Contains(location, StringComparison.Ordinal), $"Expected a finding at {location}:{Environment.NewLine}{review.Output}");
        }
    }

    /// <summary>
    /// Where the .NET SDK is not found, the review says so, names the file as not judged and is incomplete: it never passes in
    /// silence.
    /// </summary>
    [Fact]
    public void WithNoSdkTheReviewIsIncompleteAndSaysWhy()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "the program finds its own .NET by itself only where it is installed in the usual place");

        using(var sandbox = new GitSandbox())
        {
            var repository = Prepare(sandbox, ReviewSources.NoSystemTuple, TupleFree, TupleAdded);
            var environment = new Dictionary<string, string>(StringComparer.Ordinal) { ["PATH"] = PathWithoutDotnet(), ["DOTNET_ROOT"] = null };

            var review = sandbox.RunProgramWith(repository.Folder, environment, "review", "--hook", "pre-commit");

            Assert.True(review.ExitCode == 2, $"Expected the review to be incomplete, but it exited with {review.ExitCode}:{Environment.NewLine}{review.Output}{review.Error}");
            Assert.Contains("the .NET SDK was not found on this machine", review.Output, StringComparison.Ordinal);
            Assert.Contains(ExamplePath, review.Output, StringComparison.Ordinal);
            Assert.Contains("not judged: the .NET SDK was not found on this machine", review.Output, StringComparison.Ordinal);
        }
    }

    private static string PathWithoutDotnet()
    {
        var kept = new List<string>();

        var rest = Environment.GetEnvironmentVariable("PATH").AsSpan();

        while(rest.Length > 0)
        {
            var end = rest.IndexOf(Path.PathSeparator);
            var folder = end >= 0 ? rest.Slice(0, end).ToString() : rest.ToString();

            rest = end >= 0 ? rest.Slice(end + 1) : ReadOnlySpan<char>.Empty;

            if(folder.Length > 0 && !File.Exists(Path.Combine(folder, "dotnet.exe")))
                kept.Add(folder);
        }

        return string.Join(Path.PathSeparator, kept);
    }

    private static SandboxRepository Prepare(GitSandbox sandbox, string rule, string before, string after)
    {
        var repository = sandbox.CreateRepository("quick");

        repository.Write("commitfence.json", ReviewSources.Settings(rule));
        if(before != null)
            repository.Write(ExamplePath, before + "\n");

        repository.Commit("base");
        repository.Write(ExamplePath, after + "\n");
        repository.Git("add", ExamplePath);

        return repository;
    }

    // reviews the one file by its name: each const field is found by the rule its name tells, and an Unknown one by neither
    private static ProcessResult AssertFreeAndNeeded(string source)
    {
        using(var sandbox = new GitSandbox())
        {
            var repository = sandbox.CreateRepository("const");

            repository.Write("commitfence.json", ReviewSources.Settings(ReviewSources.FieldNeededAsConstant, ConstNeededByTheLanguage));
            repository.Write(ExamplePath, source + "\n");
            repository.Commit("base");

            var review = sandbox.RunProgram(repository.Folder, "review", "--files", ExamplePath);

            Assert.Equal(ConstLines(source, "Free"), FoundLines(review.Output, "CR19-1"));
            Assert.Equal(ConstLines(source, "Needed"), FoundLines(review.Output, "CONST2"));

            return review;
        }
    }

    private static ProcessResult RunScope(GitSandbox sandbox, SandboxRepository repository, string form)
    {
        if(string.CompareOrdinal(form, "--files") == 0)
            return sandbox.RunProgram(repository.Folder, "review", form, ExamplePath);

        if(string.CompareOrdinal(form, "--staged") == 0)
            return sandbox.RunProgram(repository.Folder, "review", form);

        if(string.CompareOrdinal(form, "pre-commit") == 0)
            return sandbox.RunProgram(repository.Folder, "review", "--hook", form);

        if(string.CompareOrdinal(form, "--unstaged") == 0)
        {
            repository.Git("reset", "-q");

            return sandbox.RunProgram(repository.Folder, "review", form);
        }

        var before = repository.Git("rev-parse", "HEAD");
        var after = repository.Commit("a const field");

        if(string.CompareOrdinal(form, "--all") == 0)
            return sandbox.RunProgram(repository.Folder, "review", form);

        if(string.CompareOrdinal(form, "--base") == 0)
            return sandbox.RunProgram(repository.Folder, "review", form, before, "--head", after);

        repository.Write(ExamplePath, ModeWithoutConst + "\n");

        return sandbox.Execute(new ProcessRequest
        {
            FileName = GitSandbox.ProgramPath,
            Arguments = new string[] { "review", "--hook", form, "origin", repository.Remote },
            WorkingFolder = repository.Folder,
            Environment = new Dictionary<string, string>(StringComparer.Ordinal),
            StandardInput = $"refs/heads/main {after} refs/heads/main {before}\n",
            TimeLimit = TimeSpan.FromMinutes(10)
        });
    }

    // the line of each const field whose name starts with the word, in the order of the source
    private static List<int> ConstLines(string source, string word)
    {
        var lines = TextPieces.LinesOf(source);
        var found = new List<int>();

        for(var i = 0; i < lines.Count; i++)
        {
            if(lines[i].Contains("const int " + word, StringComparison.Ordinal) || lines[i].Contains("const byte " + word, StringComparison.Ordinal) || lines[i].Contains("const string " + word, StringComparison.Ordinal))
                found.Add(i + 1);
        }

        return found;
    }

    // the line of each finding of the rule, in the order of the source
    private static List<int> FoundLines(string output, string ruleId)
    {
        var opening = ExamplePath + "(";
        var found = new List<int>();

        foreach(var line in TextPieces.LinesOf(output))
        {
            var start = line.AsSpan().IndexOf(opening, StringComparison.Ordinal);

            if(start < 0 || !line.Contains("error " + ruleId + ":", StringComparison.Ordinal))
                continue;

            var place = line.AsSpan().Slice(start + opening.Length);

            found.Add(int.Parse(place.Slice(0, place.IndexOf(',')), CultureInfo.InvariantCulture));
        }

        found.Sort();

        return found;
    }

    private static ProcessResult RunForm(GitSandbox sandbox, SandboxRepository repository, string form)
    {
        if(string.CompareOrdinal(form, "hook") == 0)
            return sandbox.RunProgram(repository.Folder, "review", "--hook", "pre-commit");

        return sandbox.RunProgram(repository.Folder, "review", "--staged", "--quick");
    }
}