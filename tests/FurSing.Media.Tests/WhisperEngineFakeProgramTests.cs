using System.Diagnostics;
using FurSing.Core.Transcription;
using FurSing.Media.Transcription;

namespace FurSing.Media.Tests;

/// <summary>
/// El envoltorio frente a un programa falso (un .cmd que hace de whisper-cli.exe): argumentos, avance, motivos de fallo y
/// cancelación. No reconoce nada ni espera al reloj real salvo el tiempo que tarda en morir un proceso matado.
/// </summary>
public sealed class WhisperEngineFakeProgramTests : IDisposable
{
    // Guarda los argumentos y la carpeta de trabajo, localiza el valor de -of y deja el cuerpo de cada prueba al final.
    // «shift» también desplaza %0: por eso la carpeta del script se guarda antes.
    private const string Header = """
        @echo off
        > "%~dp0args.txt" echo %*
        > "%~dp0cwd.txt" echo %CD%
        set HERE=%~dp0
        set OUT=
        :loop
        if "%~1"=="" goto done
        if "%~1"=="-of" set OUT=%~2
        shift
        goto loop
        :done

        """;

    private const string GoodJson = """{"result":{"language":"es"},"transcription":[{"offsets":{"from":0,"to":1000},"text":" Hola mundo","tokens":[{"text":" Hola","offsets":{"from":0,"to":500},"p":0.9,"t_dtw":50},{"text":" mundo","offsets":{"from":500,"to":1000},"p":0.8,"t_dtw":100}]}]}""";

    private readonly TempFolder _folder = new("motor");
    private readonly string _systemWithRuntime;
    private readonly string _audio;
    private readonly string _model;
    private readonly string _engine;

    public WhisperEngineFakeProgramTests()
    {
        _systemWithRuntime = _folder.Combine("system");
        foreach (var file in VisualCppRuntime.RequiredFiles)
            _folder.Touch("system", file);

        _audio = _folder.Combine("canción ñ 日本", "canto.wav");
        Directory.CreateDirectory(Path.GetDirectoryName(_audio)!);
        WavFile.Write(_audio, 44100, 2, 1);

        _model = _folder.Touch("modelos ñ é 日本", "ggml-test.bin");
        _engine = _folder.Combine("engine", "whisper-cli.cmd");
        Directory.CreateDirectory(Path.GetDirectoryName(_engine)!);
    }

    public void Dispose() => _folder.Dispose();

    private string ModelFolder => Path.GetDirectoryName(_model)!;

    private string Report(string name) => Path.Combine(Path.GetDirectoryName(_engine)!, name);

    private void Fake(string body) => File.WriteAllText(_engine, Header + body);

    private void FakeWritingJson(string json, string extra = "")
    {
        File.WriteAllText(Report("result.json"), json);
        Fake("""more >nul""" + "\r\n" + extra + """copy /y "%HERE%result.json" "%OUT%.json" >nul""" + "\r\n");
    }

    private TranscriptionRequest Request(string language = "es", int threads = 3) =>
        new(_audio, _engine, _model, "small", language, threads);

    private Task<TranscriptionResult> Run(TranscriptionRequest request, Recorder? recorder = null, CancellationToken token = default,
        string? system = null) =>
        new WhisperEngine(system ?? _systemWithRuntime).TranscribeAsync(request, recorder, token);

    private sealed class Recorder : IProgress<TranscriptionProgress>
    {
        private readonly List<TranscriptionProgress> _items = [];
        private readonly Action<TranscriptionProgress>? _onReport;

        public Recorder(Action<TranscriptionProgress>? onReport = null) => _onReport = onReport;

        public List<TranscriptionProgress> Items
        {
            get
            {
                lock (_items)
                    return [.. _items];
            }
        }

        public void Report(TranscriptionProgress value)
        {
            lock (_items)
                _items.Add(value);
            _onReport?.Invoke(value);
        }
    }

    private async Task<TranscriptionException> Fails(TranscriptionRequest request, string? system = null)
        => await Assert.ThrowsAsync<TranscriptionException>(() => Run(request, system: system));

    private void AssertNothingLeftInTheModelFolder() =>
        Assert.Equal(["ggml-test.bin"], Directory.GetFiles(ModelFolder).Select(Path.GetFileName));

    [Fact]
    public async Task ArgumentsAreExactlyThoseOfTheContractAndOnlyRelativeAsciiNames()
    {
        FakeWritingJson(GoodJson);

        var result = await Run(Request("auto", 3));

        var arguments = (await File.ReadAllTextAsync(Report("args.txt"))).Trim();
        Assert.Matches(@"^-m ggml-test\.bin -f - -l auto -ojf -of fursing-[0-9a-f]{32} -t 3 -nfa -dtw small -pp -mc 0 -sns$", arguments);
        Assert.All(arguments, c => Assert.True(c < 128));
        // cmd escribe la carpeta con su página de códigos y pierde los caracteres no ASCII: se compara la parte ASCII.
        Assert.StartsWith(Path.GetDirectoryName(ModelFolder) + Path.DirectorySeparatorChar + "modelos ",
            (await File.ReadAllTextAsync(Report("cwd.txt"))).Trim(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("es", result.Language);
        Assert.Equal(["Hola", "mundo"], result.Segments.Single().Words.Select(word => word.Text));
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public async Task ProgressLinesAndStagesAreReportedInOrder()
    {
        FakeWritingJson(GoodJson, "echo whisper_print_progress_callback: progress =  10%% 1>&2\r\necho progress = 55%% 1>&2\r\necho progress = 100%% 1>&2\r\n");
        var recorder = new Recorder();

        await Run(Request(), recorder);

        var items = recorder.Items;
        Assert.Equal(new TranscriptionProgress(TranscriptionStage.PreparingAudio, 0), items[0]);
        Assert.Equal(new TranscriptionProgress(TranscriptionStage.ReadingResult, 1), items[^1]);
        Assert.Equal([0.0, 0.1, 0.55, 1.0], items.Where(item => item.Stage == TranscriptionStage.Recognising).Select(item => item.Fraction));
        Assert.Equal(items.Select(item => item.Stage).Order(), items.Select(item => item.Stage));
    }

    [Fact]
    public async Task MissingEngine_IsReportedBeforeAnythingElse()
    {
        var ex = await Fails(Request() with { EnginePath = _folder.Combine("nada", "whisper-cli.exe") });
        Assert.Equal(TranscriptionFailure.EngineMissing, ex.Reason);
    }

    [Fact]
    public async Task ModelFileNameOutsideAscii_IsRefusedUpFrontWithAReason()
    {
        FakeWritingJson(GoodJson);
        var model = _folder.Touch("modelos", "modelo ñ 日本.bin");

        var ex = await Fails(Request() with { ModelPath = model });

        Assert.Equal(TranscriptionFailure.ModelMissing, ex.Reason);
        Assert.Contains("ASCII", ex.Message);
        Assert.False(File.Exists(Report("args.txt")));
    }

    [Fact]
    public async Task MissingModel_IsReported()
    {
        FakeWritingJson(GoodJson);
        var ex = await Fails(Request() with { ModelPath = _folder.Combine("nada", "modelo.bin") });
        Assert.Equal(TranscriptionFailure.ModelMissing, ex.Reason);
        Assert.False(File.Exists(Report("args.txt")));
    }

    [Fact]
    public async Task MissingVisualCppRuntime_IsReportedBeforeStartingTheProgram()
    {
        FakeWritingJson(GoodJson);
        var empty = _folder.Combine("sin-runtime");
        Directory.CreateDirectory(empty);

        var ex = await Fails(Request(), empty);

        Assert.Equal(TranscriptionFailure.RuntimeMissing, ex.Reason);
        Assert.False(File.Exists(Report("args.txt")));
    }

    [Fact]
    public async Task ExitCodeDllNotFound_WithTheRuntimeInstalled_IsAnIncompleteEngineFolder()
    {
        Fake("more >nul\r\necho no se encontro ggml.dll 1>&2\r\nexit /b -1073741515\r\n");

        var ex = await Fails(Request());

        Assert.Equal(TranscriptionFailure.EngineMissing, ex.Reason);
        Assert.Contains("ggml", ex.Details);
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public async Task ExitCodeDllNotFound_WithTheRuntimeGone_IsRecognisedAsMissingRuntime()
    {
        // El runtime estaba al arrancar y ya no está cuando el programa termina.
        Fake("more >nul\r\ndel /q \"" + _systemWithRuntime + @"\*.dll" + "\"\r\necho no se encontro VCRUNTIME140_1.dll 1>&2\r\nexit /b -1073741515\r\n");

        var ex = await Fails(Request());

        Assert.Equal(TranscriptionFailure.RuntimeMissing, ex.Reason);
        Assert.Contains("VCRUNTIME140_1", ex.Details);
        AssertNothingLeftInTheModelFolder();
    }

    [Theory]
    [InlineData("corrupto")]
    [InlineData("no-existe")]
    public async Task UnreadableAudio_IsReported(string kind)
    {
        FakeWritingJson(GoodJson);
        var path = _folder.Combine("malo.wav");
        if (kind == "corrupto")
            {
            var junk = new byte[4096];
            new Random(42).NextBytes(junk);
            File.WriteAllBytes(path, junk);
        }

        var ex = await Fails(Request() with { AudioPath = path });

        Assert.Equal(TranscriptionFailure.AudioUnreadable, ex.Reason);
        Assert.False(File.Exists(Report("args.txt")));
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public async Task ProgramFailure_CarriesTheLastLinesOfStandardError()
    {
        Fake("more >nul\r\nfor /l %%i in (1,1,20) do echo linea %%i 1>&2\r\nexit /b 3\r\n");

        var ex = await Fails(Request());

        Assert.Equal(TranscriptionFailure.EngineFailed, ex.Reason);
        Assert.Contains("3", ex.Message);
        Assert.Contains("linea 20", ex.Details);
        Assert.DoesNotContain("linea 1 ", ex.Details);
        Assert.DoesNotContain("linea 8 ", ex.Details);
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public async Task ExitZeroWithoutJson_IsNoResult()
    {
        Fake("more >nul\r\necho error: unknown option 1>&2\r\n");

        var ex = await Fails(Request());

        Assert.Equal(TranscriptionFailure.NoResult, ex.Reason);
        Assert.Contains("unknown option", ex.Details);
    }

    [Theory]
    [InlineData("""{"result":{"language":"es"}}""")]
    [InlineData("""{"transcription":{"no":"es un arreglo"}}""")]
    [InlineData("esto no es json")]
    [InlineData("[1,2,3]")]
    public async Task JsonWithoutTheTranscriptionArray_IsNoResult(string json)
    {
        FakeWritingJson(json);

        var ex = await Fails(Request());

        Assert.Equal(TranscriptionFailure.NoResult, ex.Reason);
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public async Task EmptyTranscriptionArray_IsAnEmptyResultNotAFailure()
    {
        FakeWritingJson("""{"result":{"language":"en"},"transcription":[]}""");

        var result = await Run(Request());

        Assert.Empty(result.Segments);
    }

    [Fact]
    public async Task ProgramThatCannotBeStarted_IsEngineFailedNotAWin32Exception()
    {
        var notAProgram = _folder.Touch("falso", "whisper-cli.exe");

        var ex = await Fails(Request() with { EnginePath = notAProgram });

        Assert.Equal(TranscriptionFailure.EngineFailed, ex.Reason);
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public async Task AlreadyCancelledToken_StartsNothing()
    {
        FakeWritingJson(GoodJson);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Request(), token: cts.Token));

        Assert.False(File.Exists(Report("args.txt")));
    }

    [Fact]
    public async Task CancelWhileThePreparingAudio_StartsNothingAndLeavesNothing()
    {
        FakeWritingJson(GoodJson);
        using var cts = new CancellationTokenSource();
        var recorder = new Recorder(item =>
        {
            if (item.Stage == TranscriptionStage.PreparingAudio)
                cts.Cancel();
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Request(), recorder, cts.Token));

        Assert.False(File.Exists(Report("args.txt")));
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public async Task CancelWhileTheProgramRuns_ReturnsPromptlyAndLeavesNoProcessAndNoFile()
    {
        // El «ping» mantiene abierto lock.txt: si sobreviviera al corte del árbol de procesos, no se podría borrar.
        Fake("more >nul\r\necho progress = 10%% 1>&2\r\n> \"%OUT%.json\" echo parcial\r\nping -n 60 127.0.0.1 > \"%HERE%lock.txt\"\r\n");
        using var cts = new CancellationTokenSource();
        var recorder = new Recorder(item =>
        {
            if (item is { Stage: TranscriptionStage.Recognising, Fraction: > 0 })
                cts.Cancel();
        });

        var clock = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Request(), recorder, cts.Token));
        clock.Stop();

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Tardó {clock.ElapsedMilliseconds} ms");
        File.Delete(Report("lock.txt"));
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public async Task CancelWhileTheAudioIsStillBeingWritten_UnblocksTheWriteAndKillsTheProgram()
    {
        // No lee la entrada: con casi cinco minutos de audio la tubería se llena y la escritura se queda esperando.
        WavFile.Write(_audio, 16000, 1, 280);
        Fake("ping -n 60 127.0.0.1 > \"%HERE%lock.txt\"\r\n");
        using var cts = new CancellationTokenSource();
        var recorder = new Recorder(item =>
        {
            if (item is { Stage: TranscriptionStage.Recognising, Fraction: 0 })
                _ = Task.Delay(300).ContinueWith(_ => cts.Cancel(), TaskScheduler.Default);
        });

        var clock = Stopwatch.StartNew();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Run(Request(), recorder, cts.Token));
        clock.Stop();

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Tardó {clock.ElapsedMilliseconds} ms");
        File.Delete(Report("lock.txt"));
        AssertNothingLeftInTheModelFolder();
    }

    [Fact]
    public void AudioIsConvertedTo16KhzMono16BitWav()
    {
        var wav = WhisperAudio.Decode(_audio, CancellationToken.None);

        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
        Assert.Equal(1, BitConverter.ToInt16(wav, 22));
        Assert.Equal(16000, BitConverter.ToInt32(wav, 24));
        Assert.Equal(16, BitConverter.ToInt16(wav, 34));
        var data = BitConverter.ToInt32(wav, 40);
        Assert.Equal(wav.Length - 44, data);
        Assert.InRange(data / 2, 15_000, 17_000); // Un segundo.
        var peak = Enumerable.Range(0, data / 2).Max(i => Math.Abs((int)BitConverter.ToInt16(wav, 44 + 2 * i)));
        Assert.InRange(peak, 9_000, 14_000);
    }

    [Fact]
    public void SilentFileWithNoSamples_IsUnreadable()
    {
        var empty = _folder.Combine("vacio.wav");
        WavFile.Write(empty, 16000, 1, 0);

        var ex = Assert.Throws<TranscriptionException>(() => WhisperAudio.Decode(empty, CancellationToken.None));

        Assert.Equal(TranscriptionFailure.AudioUnreadable, ex.Reason);
    }
}
