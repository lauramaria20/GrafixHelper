using System.Text.RegularExpressions;
using GrafixHelper;

internal static class LiveAiChecks
{
    public static async Task<int> Run()
    {
        var fixtureFolder = Path.Combine(AppContext.BaseDirectory, "live-fixtures");
        var fixtures = new[] { "Pontaj-QA.pdf", "Pontaj-QA.png", "Pontaj-QA.csv" }
            .Select(name => (Name: name, Bytes: File.ReadAllBytes(Path.Combine(fixtureFolder, name)))).ToArray();
        var token = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        if (string.IsNullOrWhiteSpace(token) && OperatingSystem.IsWindows())
            token = Credentials.Read();
        if (string.IsNullOrWhiteSpace(token))
        {
            Console.Error.WriteLine("Live AI check requires the GrafixHelper Windows credential or OPENAI_API_KEY.");
            return 2;
        }

        var directory = Directory.CreateTempSubdirectory("grafix-live-ai-");
        try
        {
            var workspace = new Workspace(directory.FullName);
            var route = Routes.Find("Salix · Pontaj");
            var inputs = fixtures.Select(fixture =>
                (fixture.Bytes, Draft: workspace.Add(fixture.Name, fixture.Bytes, route).Single())).ToArray();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            var pending = inputs.Select(input => Read(input.Draft, input.Bytes, token, route, timeout.Token)).ToList();
            var successful = new List<Guid>();
            while (pending.Count > 0)
            {
                var next = await Task.WhenAny(pending);
                pending.Remove(next);
                var (draft, bytes, readings) = await next;
                if (readings == null)
                    continue;

                var saved = workspace.ApplyAi(draft, readings, bytes);
                successful.Add(saved.Id);
                Console.WriteLine($"PASS {saved.Name} produced a synthetic timesheet proposal.");
            }

            var reopened = new Workspace(directory.FullName);
            if (successful.Any(id => !reopened.Documents.Any(doc => doc.Id == id && doc.Read && IsExpected(doc.Fields))))
                throw new InvalidDataException("A successful live proposal did not survive reopening.");
            Console.WriteLine($"Verified successful proposals after reopening: {successful.Count}/{inputs.Length}.");
            return successful.Count == inputs.Length ? 0 : 1;
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static async Task<(Document Draft, byte[] Bytes, IReadOnlyList<ReadDraft>? Readings)> Read(
        Document draft, byte[] bytes, string token, EntryRoute route, CancellationToken cancellation)
    {
        try
        {
            var readings = await OpenAiReader.ReadAsync(bytes, draft.Extension, token, OpenAiReader.DefaultModel, route, cancellation);
            if (readings.Count != 1 || !IsExpected(readings[0].Fields))
                throw new InvalidDataException("The response did not contain the expected employee and hours.");
            return (draft, bytes, readings);
        }
        catch (Exception error) when (error is InvalidDataException or HttpRequestException or OperationCanceledException)
        {
            Console.Error.WriteLine($"FAIL {draft.Name}: {error.Message}");
            return (draft, bytes, null);
        }
    }

    private static bool IsExpected(IEnumerable<EntryField> fields) =>
        fields.Any(field => field.Name == "Angajat" && field.Value.Contains("QA Example", StringComparison.OrdinalIgnoreCase)) &&
        fields.Any(field => field.Name == "Ore lucrate" && Regex.IsMatch(field.Value, @"\b160\b"));
}
