using System.Net;
using System.Text;
using System.Text.Json;
using GrafixHelper;

internal static class AiTransportChecks
{
    public static async Task Run(string successfulResponse)
    {
        var route = Routes.Find("Salix · Pontaj");
        var attempts = 0;
        using var client = new HttpClient(new Handler(async (request, token) =>
        {
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            var input = body.RootElement.GetProperty("input")[0].GetProperty("content")[1];
            if (request.Method != HttpMethod.Post || request.RequestUri?.AbsolutePath != "/v1/responses" ||
                request.Headers.Authorization?.Parameter != "synthetic-token" ||
                input.GetProperty("type").GetString() != "input_image" ||
                !input.GetProperty("image_url").GetString()!.StartsWith("data:image/png;base64,"))
                throw new InvalidOperationException("AI image request did not use the expected Responses API contract.");

            return ++attempts == 1
                ? new HttpResponseMessage(HttpStatusCode.TooManyRequests)
                : new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(successfulResponse, Encoding.UTF8, "application/json")
                };
        }));

        var fixture = "synthetic image payload"u8.ToArray();
        try
        {
            await OpenAiReader.ReadAsync(client, fixture, ".png", "synthetic-token", "test", route, CancellationToken.None);
            throw new InvalidOperationException("A rate-limited AI request was accepted.");
        }
        catch (InvalidDataException error) when (error.Message.Contains("Limita API"))
        {
        }

        var result = await OpenAiReader.ReadAsync(client, fixture, ".png", "synthetic-token", "test", route, CancellationToken.None);
        if (attempts != 2 || result.Single().Fields.Single().Value != "160")
            throw new InvalidOperationException("Retrying the rate-limited request did not recover its AI draft.");
        Console.WriteLine("PASS AI transport maps rate limits and an explicit retry can succeed");

        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var cancellation = new CancellationTokenSource();
        using var slowClient = new HttpClient(new Handler(async (_, token) =>
        {
            started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }));

        var pending = OpenAiReader.ReadAsync(slowClient, fixture, ".png", "synthetic-token", "test", route, cancellation.Token);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();
        try
        {
            await pending.WaitAsync(TimeSpan.FromSeconds(5));
            throw new InvalidOperationException("The canceled AI request returned successfully.");
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            Console.WriteLine("PASS AI cancellation interrupts an in-flight HTTP request");
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }
}
