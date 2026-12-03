using System.Collections.Generic;
using System.Threading;
using CF.Core.Fixes;
using CF.Core.Rules;
using CF.Tests.CodeGeneration;
using Xunit;
using static CF.Tests.Analysis.Fixing.Declarations.DeclarationFixSupport;
using static CF.Tests.Analysis.Fixing.FixRunSupport;
using static CF.Tests.Analysis.Fixing.FixSupport;

namespace CF.Tests.Analysis.Fixing.Declarations;

/// <summary>
/// Two fixes of declarations at the same time, on two threads, give what each gives alone: the writer of the model is one
/// static buffer, and the lock of the class that calls it holds.
/// </summary>
[Collection(CodeGenerationCollection.Name)]
public sealed class DeclarationConcurrencyTests
{
    private static int Rounds { get; } = 25;

    /// <summary>
    /// A fix of the access of a method and a fix of the modifiers of a field, run many times over on two threads, each give the
    /// result of the same fix run alone.
    /// </summary>
    [Fact]
    public void TwoFixesAtTheSameTimeGiveWhatEachGivesAlone()
    {
        var methodText = Lines("class A", "{", "    internal void Save()", "    {", "    }", "}");
        var fieldText = Lines("class B", "{", "    private int _count;", "}");
        var methodRule = Value("T-A", "method", "declaredAccess", Text("public"));
        var fieldRule = ModifiersMatching("T-B", "field", "*readonly*");
        var aloneMethod = Fix(methodText, methodRule);
        var aloneField = Fix(fieldText, fieldRule);
        var first = new FixingThread(methodText, methodRule, Rounds);
        var second = new FixingThread(fieldText, fieldRule, Rounds);
        var firstThread = new Thread(new ThreadStart(first.Run));
        var secondThread = new Thread(new ThreadStart(second.Run));

        firstThread.Start();
        secondThread.Start();
        firstThread.Join();
        secondThread.Join();

        Assert.Equal(Rounds, first.Results.Count);
        Assert.Equal(Rounds, second.Results.Count);

        foreach(var result in first.Results)
        {
            Assert.Equal(aloneMethod.Text, result.Text);
            Assert.Equal(aloneMethod.Changes, result.Changes);
        }

        foreach(var result in second.Results)
        {
            Assert.Equal(aloneField.Text, result.Text);
            Assert.Equal(aloneField.Changes, result.Changes);
        }
    }

    /// <summary>
    /// One thread's fixes of a text, made again and again.
    /// </summary>
    private sealed class FixingThread
    {
        private readonly string _text;
        private readonly RuleDefinition _rule;
        private readonly int _rounds;

        public FixingThread(string text, RuleDefinition rule, int rounds)
        {
            _text = text;
            _rule = rule;
            _rounds = rounds;
        }

        public List<FixedCode> Results { get; } = new List<FixedCode>();

        public void Run()
        {
            for(var i = 0; i < _rounds; i++)
            {
                Results.Add(Fix(_text, _rule));
            }
        }
    }
}