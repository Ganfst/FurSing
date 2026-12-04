using FurSing.Core.Transcription;

namespace FurSing.App.Tests.Fakes;

/// <summary>
/// Motor falso: no arranca ningún programa. Cada petición se registra y la contesta <see cref="OnTranscribe"/>
/// (por defecto, el resultado de <see cref="DefaultResult"/>).
/// </summary>
public sealed class FakeTranscriptionEngine : ITranscriptionEngine
{
    public List<TranscriptionRequest> Requests { get; } = [];

    public TranscriptionResult DefaultResult { get; set; } = Words("en", ("Hello", 1000, 1400), ("brave", 1500, 1900), ("world", 2000, 2600));

    public Func<TranscriptionRequest, IProgress<TranscriptionProgress>?, CancellationToken, Task<TranscriptionResult>>? OnTranscribe { get; set; }

    public Task<TranscriptionResult> TranscribeAsync(
        TranscriptionRequest request, IProgress<TranscriptionProgress>? progress, CancellationToken cancellationToken)
    {
        lock (Requests)
            Requests.Add(request);

        cancellationToken.ThrowIfCancellationRequested();
        return OnTranscribe is { } handler ? handler(request, progress, cancellationToken) : Task.FromResult(DefaultResult);
    }

    /// <summary>Un resultado de una sola frase con las palabras y tiempos dados.</summary>
    public static TranscriptionResult Words(string language, params (string Text, int StartMs, int EndMs)[] words) =>
        new(language, [new TranscribedSegment(words[0].StartMs, words[^1].EndMs,
            [.. words.Select(word => new TranscribedWord(word.Text, word.StartMs, word.EndMs, 0.9))])]);

    /// <summary>Respuesta que se queda esperando hasta que se cancele la petición o se suelte <paramref name="release"/>.</summary>
    public static Func<TranscriptionRequest, IProgress<TranscriptionProgress>?, CancellationToken, Task<TranscriptionResult>> Blocked(
        TaskCompletionSource started, TaskCompletionSource release, TranscriptionResult result) =>
        async (_, _, token) =>
        {
            started.TrySetResult();
            await release.Task.WaitAsync(token);
            return result;
        };
}
