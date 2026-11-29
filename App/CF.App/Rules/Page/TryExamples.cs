namespace CF.App.Rules.Page;

/// <summary>
/// The code that "Load an example" puts in the box of Try it: one for each kind of artifact that can be tried on code alone, each with
/// several artifacts that differ in what rules are written about. A kind with no example (a usage needs the build) has no button.
/// </summary>
internal static class TryExamples
{
    private static string IfStatement { get; } = """
        public void Send(Invoice invoice)
        {
            if(invoice == null)
            {
                return;
            }

            if(invoice.Lines.Count == 0)
                return;

            if(invoice.Total < 0)
            {
                log.Warn("Negative total");
                invoice.Total = 0;
            }
        }
        """;

    private static string Method { get; } = """
        internal class InvoiceMailer
        {
            public void Send(Invoice invoice)
            {
                Deliver(Compose(invoice));
            }

            internal bool CanSend(Invoice invoice)
            {
                return invoice.Total > 0;
            }

            private Message Compose(Invoice invoice)
            {
                return new Message(invoice.Number);
            }
        }
        """;

    private static string Class { get; } = """
        /// <summary>Sends invoices by mail.</summary>
        public sealed class InvoiceMailer
        {
            public void Send(Invoice invoice) { }
        }

        internal class InvoiceArchive
        {
            private void Purge(int days) { }
        }

        internal static partial class InvoiceRules
        {
            public static bool IsDue(Invoice invoice) { return invoice.Days > 30; }
        }
        """;

    private static string Construct { get; } = """
        public string FormatCustomer(Invoice invoice)
        {
            var name = invoice?.Customer ?? "Cash";
            List<string> tags = new();
            return tags.FirstOrDefault(tag => tag.Length > 0) ?? name;
        }
        """;

    private static string Loop { get; } = """
        public void ProcessBatch(Invoice[] invoices)
        {
            for(var i = 0; i < invoices.Length; i++)
            {
                foreach(var line in invoices[i].Lines)
                    Record(line);

                for(var j = 1; j < 4; j++)
                {
                    Step(i, j);
                }
            }
        }
        """;

    private static string Field { get; } = """
        internal class InvoiceBatch
        {
            /// <summary>Maximum number of invoices in one batch.</summary>
            public static readonly int MaxSize = 100;
            private const int _retryLimit = 3;
            private int _count, _skipped;
        }
        """;

    private static string Statement { get; } = """
        public static class InvoiceTotals
        {
            public static int Sum(int[] amounts)
            {
                var total = 0;
                if(amounts.Length == 0)
                    return 0;
                foreach(var amount in amounts)
                {
                    total = total + amount;
                }

                return total;
            }
        }
        """;

    private static string Property { get; } = """
        internal class InvoiceBatch
        {
            /// <summary>The batch's number.</summary>
            public int Number { get; private set; }
            internal string Customer { get; set; }
            public bool IsClosed { get; init; }
        }
        """;

    private static string Constructor { get; } = """
        public class InvoiceBatch
        {
            static InvoiceBatch()
            {
            }

            /// <summary>Creates an empty batch.</summary>
            public InvoiceBatch()
            {
            }

            internal InvoiceBatch(string name, int limit)
            {
                Name = name;
                Limit = limit;
            }
        }
        """;

    private static string SwitchStatement { get; } = """
        internal class InvoiceStatus
        {
            public string DescribeCode(int code)
            {
                switch(code)
                {
                    case 0:
                        return "Draft";
                    case 1:
                        return "Sent";
                    default:
                        return "Unknown";
                }
            }

            public int TaxRate(bool exempt)
            {
                switch(exempt)
                {
                    case true:
                        return 0;
                    default:
                        return 20;
                }
            }
        }
        """;

    /// <summary>
    /// The example for an artifact named in words ("if statement", "method", "class", "construct", "loop", "field",
    /// "constructor", "switch statement", "statement", "property"), or null when there is none.
    /// </summary>
    public static string For(string artifactWords)
    {
        if(string.CompareOrdinal(artifactWords, "if statement") == 0)
            return IfStatement;

        if(string.CompareOrdinal(artifactWords, "method") == 0)
            return Method;

        if(string.CompareOrdinal(artifactWords, "class") == 0)
            return Class;

        if(string.CompareOrdinal(artifactWords, "construct") == 0)
            return Construct;

        if(string.CompareOrdinal(artifactWords, "loop") == 0)
            return Loop;

        if(string.CompareOrdinal(artifactWords, "field") == 0)
            return Field;

        if(string.CompareOrdinal(artifactWords, "constructor") == 0)
            return Constructor;

        if(string.CompareOrdinal(artifactWords, "switch statement") == 0)
            return SwitchStatement;

        if(string.CompareOrdinal(artifactWords, "statement") == 0)
            return Statement;

        if(string.CompareOrdinal(artifactWords, "property") == 0)
            return Property;

        return null;
    }
}