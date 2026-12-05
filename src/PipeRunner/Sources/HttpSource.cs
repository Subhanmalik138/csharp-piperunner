using System.Text.Json;

namespace PipeRunner.Sources;

/// <summary>
/// HTTP source: GETs a URL and parses the body as a JSON array of objects
/// or as JSON Lines, depending on the pipeline's source.format.
/// </summary>
public sealed class HttpSource : ISource
{
    private readonly string _url;
    private readonly string _format;
    private readonly HttpClient _client;
    private readonly bool _ownsClient;

    public HttpSource(string url, string format, HttpClient? client = null)
    {
        _url = url;
        _format = format.ToLowerInvariant();
        _ownsClient = client is null;
        _client = client ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
    }

    public IEnumerable<Row> Read()
    {
        string body;
        try
        {
            using var response = _client.GetAsync(_url).GetAwaiter().GetResult();
            response.EnsureSuccessStatusCode();
            body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
        }
        catch (HttpRequestException ex)
        {
            throw new PipelineException($"HTTP source '{_url}' failed: {ex.Message}");
        }
        catch (TaskCanceledException)
        {
            throw new PipelineException($"HTTP source '{_url}' timed out.");
        }
        finally
        {
            if (_ownsClient)
                _client.Dispose();
        }

        if (_format == "json-array")
        {
            JsonDocument document;
            try
            {
                document = JsonDocument.Parse(body);
            }
            catch (JsonException ex)
            {
                throw new PipelineException($"HTTP source '{_url}' returned invalid JSON: {ex.Message}");
            }

            using (document)
            {
                if (document.RootElement.ValueKind != JsonValueKind.Array)
                    throw new PipelineException($"HTTP source '{_url}': expected a JSON array.");
                foreach (var element in document.RootElement.EnumerateArray())
                {
                    if (element.ValueKind != JsonValueKind.Object)
                        throw new PipelineException($"HTTP source '{_url}': array items must be JSON objects.");
                    yield return FromObject(element);
                }
            }
        }
        else
        {
            var lineNumber = 0;
            using var reader = new StringReader(body);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                lineNumber++;
                if (string.IsNullOrWhiteSpace(line))
                    continue;
                JsonDocument document;
                try
                {
                    document = JsonDocument.Parse(line);
                }
                catch (JsonException ex)
                {
                    throw new PipelineException($"HTTP source '{_url}' line {lineNumber}: {ex.Message}");
                }
                using (document)
                {
                    if (document.RootElement.ValueKind != JsonValueKind.Object)
                        throw new PipelineException($"HTTP source '{_url}' line {lineNumber}: each line must be a JSON object.");
                    yield return FromObject(document.RootElement);
                }
            }
        }
    }

    private static Row FromObject(JsonElement element)
    {
        var row = new Row();
        foreach (var property in element.EnumerateObject())
            row[property.Name] = JsonlSource.ConvertValue(property.Value);
        return row;
    }
}
