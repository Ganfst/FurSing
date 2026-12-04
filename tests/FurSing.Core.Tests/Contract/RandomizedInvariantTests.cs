using FurSing.Core.Lyrics;
using FurSing.Core.Model;
using FurSing.Core.Timing;
using static FurSing.Core.Tests.Contract.ContractKit;

namespace FurSing.Core.Tests.Contract;

/// <summary>
/// Pruebas aleatorias con semilla fija. El oráculo (R-MARK, R-END, R-CLEAR, R-WINDOW, R-NORM, R-COMP) está escrito
/// aquí a partir del contrato, sin mirar la implementación.
/// </summary>
public class RandomizedInvariantTests(Xunit.Abstractions.ITestOutputHelper output)
{
    private const int Runs = 400;
    private const int OpsPerRun = 45;

    /// <summary>Resumen de la última pasada, para diagnóstico.</summary>
    public static string Stats { get; private set; } = "";

    [Fact]
    public void Mixed_operations_keep_normal_form_and_every_oracle_prediction()
    {
        var failures = new List<string>();
        int totalOps = 0, accepted = 0, rejected = 0, noRoom = 0, undos = 0, merges = 0, keeping = 0, losing = 0;
        for (var run = 0; run < Runs && failures.Count < 12; run++)
        {
            var driver = new Driver(run, new Random(7000 + run));
            try
            {
                driver.Execute();
            }
            catch (RunFailure failure)
            {
                failures.Add(failure.Message);
            }
            catch (Exception ex)
            {
                failures.Add($"run {run}: excepción {ex.GetType().Name}: {ex.Message}\n   operaciones recientes: {driver.Recent()}");
            }

            totalOps += driver.Ops;
            accepted += driver.AcceptedMarks;
            rejected += driver.RejectedMarks;
            noRoom += driver.NoRoomMarks;
            undos += driver.Undos;
            merges += driver.Merges;
            keeping += driver.MergesKeeping;
            losing += driver.MergesLosing;
        }

        Assert.True(failures.Count == 0, $"{failures.Count} corridas fallidas ({totalOps} operaciones ejecutadas):\n" + string.Join("\n", failures));
        Assert.True(totalOps >= Runs * 40, $"Se ejecutaron muy pocas operaciones: {totalOps}");

        // El generador debe ejercitar de verdad cada tipo de operación; si no, una pasada en verde no probaría nada.
        Stats = $"ops {totalOps}, marcas aceptadas {accepted}, rechazadas {rejected}, NoRoom {noRoom}, deshacer {undos}, mezclas {merges} (conservan {keeping}, pierden {losing})";
        output.WriteLine(Stats);
        Assert.True(accepted >= 1500 && rejected >= 800 && undos >= 150 && merges >= 1500 && keeping >= 600 && losing >= 300, Stats);
    }

    [Fact]
    public void Normalize_matches_the_contract_oracle_on_random_garbage()
    {
        var failures = new List<string>();
        for (var run = 0; run < 600 && failures.Count < 10; run++)
        {
            var rnd = new Random(91000 + run);
            var lines = new List<LyricLine>();
            var nl = rnd.Next(0, 5);
            for (var l = 0; l < nl; l++)
            {
                var line = new LyricLine();
                var nw = rnd.Next(0, 5);
                for (var w = 0; w < nw; w++)
                {
                    line.Words.Add(new LyricWord
                    {
                        Text = "w" + l + w,
                        StartMs = rnd.Next(10) < 3 ? null : rnd.Next(-100, 5000),
                        EndMs = rnd.Next(10) < 3 ? null : rnd.Next(-100, 6000),
                    });
                }

                lines.Add(line);
            }

            var cap = new[] { 100, 300, 1500, 10000, 50000, -1 }[rnd.Next(6)];
            var expected = Clone(lines);
            var expectedChanged = NormalizeOracle(expected, cap);
            var before = Snap(lines);

            var changed = LyricsTiming.Normalize(lines, cap);
            var problem = NormalForm.Check(lines);
            if (problem is not null)
                failures.Add($"run {run}: no queda en forma normal ({problem}); entrada {Describe(before)}");
            else if (!Snap(expected).SequenceEqual(Snap(lines)))
                failures.Add($"run {run}: resultado distinto del oráculo, cap {cap}. Entrada {Describe(before)}. Esperado {Render(expected)}. Real {Render(lines)}");
            else if (changed != expectedChanged)
                failures.Add($"run {run}: devolvió {changed} cambios y el oráculo cuenta {expectedChanged}. Entrada {Describe(before)}");
            else
            {
                var again = Snap(lines);
                if (LyricsTiming.Normalize(lines, cap) != 0 || !again.SequenceEqual(Snap(lines)))
                    failures.Add($"run {run}: no es idempotente. Entrada {Describe(before)}");
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact]
    public void CompensateMarkTime_matches_the_formula_on_random_inputs()
    {
        var rnd = new Random(4242);
        for (var i = 0; i < 5000; i++)
        {
            var pos = rnd.Next(4) switch { 0 => int.MinValue + rnd.Next(100), 1 => int.MaxValue - rnd.Next(100), _ => rnd.Next(-500, 20000) };
            var q = rnd.Next(5) switch { 0 => int.MinValue, 1 => int.MaxValue, _ => rnd.Next(-10, 700) };
            var l = rnd.Next(5) switch { 0 => int.MinValue, 1 => int.MaxValue, _ => rnd.Next(-10, 1200) };
            long qq = q is >= 20 and <= 500 ? q : 0;
            long ll = Math.Clamp(l, 0, 1000);
            var expected = (int)Math.Max(0, pos - qq - ll);
            Assert.True(expected == LyricsTiming.CompensateMarkTime(pos, q, l), $"({pos},{q},{l}) esperado {expected}");
        }
    }

    private static string Describe(IEnumerable<(string Text, int? Start, int? End)> snap)
        => string.Join(" ", snap.Select(s => $"{s.Text}[{Fmt(s.Start)}:{Fmt(s.End)}]"));

    private static int NormalizeOracle(List<LyricLine> lines, int capArgument)
    {
        var cap = Math.Clamp(capArgument, TimingRules.MinPhraseEndCapMs, TimingRules.MaxPhraseEndCapMs);
        var flat = lines.SelectMany(l => l.Words).ToList();
        var changed = new HashSet<int>();
        LyricWord? last = null;
        var lastIndex = -1;
        for (var i = 0; i < flat.Count; i++)
        {
            var w = flat[i];
            if (w.StartMs is null)
            {
                if (w.EndMs is not null)
                {
                    w.EndMs = null;
                    changed.Add(i);
                }

                continue;
            }

            if (w.StartMs < 0 || (last is not null && w.StartMs < last.StartMs + 50))
            {
                w.StartMs = null;
                w.EndMs = null;
                changed.Add(i);
                continue;
            }

            if (last is not null && last.EndMs is { } lastEnd && lastEnd > w.StartMs)
            {
                last.EndMs = w.StartMs;
                changed.Add(lastIndex);
            }

            last = w;
            lastIndex = i;
        }

        var o = new TimingOptions(0, cap);
        for (var i = 0; i < flat.Count; i++)
        {
            var w = flat[i];
            if (w.StartMs is { } s && (w.EndMs is null || w.EndMs < s + 50))
            {
                w.EndMs = DerivedEnd(lines, i, o);
                changed.Add(i);
            }
        }

        return changed.Count;
    }

    /// <summary>R-END escrito desde el contrato sobre el estado actual de las líneas.</summary>
    private static int DerivedEnd(IReadOnlyList<LyricLine> lines, int index, TimingOptions o)
    {
        var flat = lines.SelectMany((l, li) => l.Words.Select(w => (W: w, Line: li))).ToList();
        var (word, line) = flat[index];
        long s = word.StartMs!.Value;
        if (index + 1 < flat.Count && flat[index + 1].Line == line && flat[index + 1].W.StartMs is { } nextStart)
            return nextStart;

        var e = s + o.PhraseEndCapMs;
        for (var j = index + 1; j < flat.Count; j++)
        {
            if (flat[j].W.StartMs is { } st)
            {
                e = Math.Min(e, st);
                break;
            }
        }

        if (o.DurationMs > 0 && o.DurationMs >= s + 50)
            e = Math.Min(e, o.DurationMs);
        return (int)e;
    }

    private sealed class RunFailure(string message) : Exception(message);

    private sealed class Driver
    {
        private static readonly string[] Vocab =
            ["la", "sol", "mar", "luz", "amor", "noche", "día", "vida", "tú", "yo", "sí", "no", "cielo", "fuego", "oh", "Adiós"];

        private readonly int _run;
        private readonly Random _rnd;
        private readonly List<string> _log = [];
        private List<LyricLine> _lines = [];
        private TimingOptions _opt = new(60000);
        private int _latency;
        private SyncSession _session = null!;
        private bool _running;
        private bool _armed;

        public Driver(int run, Random rnd)
        {
            _run = run;
            _rnd = rnd;
        }

        public int Ops { get; private set; }
        public int AcceptedMarks { get; private set; }
        public int RejectedMarks { get; private set; }
        public int NoRoomMarks { get; private set; }
        public int Undos { get; private set; }
        public int Merges { get; private set; }
        public int MergesKeeping { get; private set; }
        public int MergesLosing { get; private set; }

        public string Recent() => string.Join(" ; ", _log.TakeLast(8));

        [System.Diagnostics.CodeAnalysis.DoesNotReturn]
        private void Fail(string message)
            => throw new RunFailure($"run {_run}: {message}\n   estado: {Render(_lines)}\n   opciones: dur {_opt.DurationMs} tope {_opt.PhraseEndCapMs} latencia {_latency}\n   operaciones recientes: {Recent()}");

        public void Execute()
        {
            _opt = new TimingOptions(new[] { 60000, 8000, 0 }[_rnd.Next(3)], new[] { 300, 1500, 5000 }[_rnd.Next(3)]);
            _latency = new[] { 0, 0, 150, 1000 }[_rnd.Next(4)];
            _lines = LyricsParser.Parse(RandomText());
            if (_rnd.Next(5) == 0)
                _lines.Insert(_rnd.Next(_lines.Count + 1), new LyricLine());
            NewSession();

            for (var i = 0; i < OpsPerRun; i++)
            {
                var r = _rnd.Next(100);
                if (r < 35) DoMark();
                else if (r < 40) DoClearWord();
                else if (r < 45) DoClearFrom();
                else if (r < 75) DoSession();
                else DoMerge();
                Ops++;
                var problem = NormalForm.Check(_lines);
                if (problem is not null)
                    Fail($"forma normal rota tras '{_log.LastOrDefault()}': {problem}");
                if (_session.IsRunning != _running)
                    Fail($"IsRunning es {_session.IsRunning} y el modelo espera {_running}");
                if (_session.NextWord != LyricsTiming.FindNextToMark(_lines))
                    Fail("NextWord distinto de FindNextToMark");
            }
        }

        private void NewSession()
        {
            _session = new SyncSession(_lines, _opt, _latency);
            _running = false;
            _armed = false;
        }

        private string RandomWord()
        {
            var w = Vocab[_rnd.Next(Vocab.Length)];
            return _rnd.Next(6) switch { 0 => w + "!", 1 => char.ToUpperInvariant(w[0]) + w[1..], _ => w };
        }

        private string RandomText()
        {
            var sb = new System.Text.StringBuilder();
            var lines = _rnd.Next(1, 6);
            for (var l = 0; l < lines; l++)
            {
                if (l > 0)
                {
                    sb.Append('\n');
                    if (_rnd.Next(3) == 0)
                        sb.Append('\n');
                }

                sb.Append(string.Join(' ', Enumerable.Range(0, _rnd.Next(1, 5)).Select(_ => RandomWord())));
            }

            return sb.ToString();
        }

        private List<(LyricWord W, int Line)> FlatL(IReadOnlyList<LyricLine> lines)
            => lines.SelectMany((l, li) => l.Words.Select(w => (w, li))).ToList();

        private int Synced(IReadOnlyList<LyricLine> lines) => FlatL(lines).Count(x => x.W.StartMs is not null);

        // ---------- Mark ----------

        private int PickTime()
        {
            var flat = FlatL(_lines);
            var k = flat.FindIndex(x => x.W.StartMs is null);
            var r = _rnd.Next(100);
            if (r < 55)
            {
                var baseTime = k > 0 ? flat[k - 1].W.StartMs!.Value : 0;
                return baseTime + _rnd.Next(30, 1200);
            }

            if (r < 80)
            {
                var starts = flat.Where(x => x.W.StartMs is not null).Select(x => x.W.StartMs!.Value).ToList();
                if (starts.Count > 0)
                    return Math.Max(0, starts[_rnd.Next(starts.Count)] + _rnd.Next(-100, 101));
            }

            return _rnd.Next(0, (_opt.DurationMs > 0 ? _opt.DurationMs : 60000) + 200);
        }

        private (MarkOutcome Outcome, int K, int Lo, int? HiNext, int? HiEnd) Predict(IReadOnlyList<LyricLine> lines, int t, bool guard)
        {
            var flat = FlatL(lines);
            var k = flat.FindIndex(x => x.W.StartMs is null);
            if (k < 0)
                return (MarkOutcome.NothingToMark, -1, 0, null, null);

            var lo = k > 0 ? flat[k - 1].W.StartMs!.Value + 50 : 0;
            var c = flat.FindIndex(k + 1, x => x.W.StartMs is not null);
            int? hiNext = c >= 0 ? flat[c].W.StartMs!.Value - 50 : null;
            int? hiEnd = _opt.DurationMs > 0 ? _opt.DurationMs - 50 : null;
            if (hiNext is { } hn && hn < lo)
                return (MarkOutcome.NoRoom, k, lo, hiNext, hiEnd);
            if (guard && k > 0)
            {
                var g = flat[k - 1].W.StartMs!.Value + 150;
                if ((hiNext is null || g <= hiNext) && (hiEnd is null || g <= hiEnd))
                    lo = g;
            }

            if (t < lo) return (MarkOutcome.TooCloseToPrevious, k, lo, hiNext, hiEnd);
            if (hiNext is { } h && t > h) return (MarkOutcome.TooCloseToNext, k, lo, hiNext, hiEnd);
            if (hiEnd is { } he && t > he) return (MarkOutcome.PastAudioEnd, k, lo, hiNext, hiEnd);
            return (MarkOutcome.Accepted, k, lo, hiNext, hiEnd);
        }

        /// <summary>Comprueba un resultado de Mark/Tap contra el oráculo y contra el estado anterior.</summary>
        private void CheckMark(List<LyricLine> before, int t, bool guard, MarkResult actual, string tag)
        {
            var (outcome, k, _, _, _) = Predict(before, t, guard);
            _log.Add($"{tag} t={t} guard={guard} -> {actual.Outcome}");
            if (actual.IsAccepted) AcceptedMarks++; else RejectedMarks++;
            if (actual.Outcome == MarkOutcome.NoRoom) NoRoomMarks++;
            if (actual.Outcome != outcome)
                Fail($"{tag}: resultado {actual.Outcome} y el oráculo predice {outcome} (t={t}, guarda={guard}); antes: {Render(before)}");

            if (outcome != MarkOutcome.Accepted)
            {
                if (!Snap(before).SequenceEqual(Snap(_lines)))
                    Fail($"{tag}: un rechazo ({outcome}) modificó la hoja; antes: {Render(before)}");
                var expectedWord = k < 0 ? (WordRef?)null : Ref(_lines, k);
                if (actual.Word != expectedWord || actual.Previous is not null)
                    Fail($"{tag}: Word/Previous incorrectos en un rechazo: {actual}");
                return;
            }

            var expected = Clone(before);
            var flat = FlatL(expected);
            flat[k].W.StartMs = t;
            flat[k].W.EndMs = DerivedEnd(expected, k, _opt);
            if (k > 0)
            {
                var p = flat[k - 1];
                p.W.EndMs = p.Line == flat[k].Line ? t : Math.Min(p.W.EndMs ?? t, t);
            }

            if (!Snap(expected).SequenceEqual(Snap(_lines)))
                Fail($"{tag}: la marca aceptada dejó {Render(_lines)} y el oráculo espera {Render(expected)}; antes: {Render(before)}");
            WordRef? expectedPrev = k > 0 ? Ref(_lines, k - 1) : null;
            if (actual.Word != Ref(_lines, k) || actual.Previous != expectedPrev)
                Fail($"{tag}: Word/Previous incorrectos: {actual}");
        }

        private void DoMark()
        {
            var t = PickTime();
            var guard = _rnd.Next(4) == 0;
            var before = Clone(_lines);
            var r = LyricsTiming.Mark(_lines, t, _opt, guard);
            CheckMark(before, t, guard, r, "Mark");
        }

        // ---------- Clear ----------

        private void ApplyClearWord(List<LyricLine> lines, int index)
        {
            var flat = FlatL(lines);
            flat[index].W.StartMs = null;
            flat[index].W.EndMs = null;
            var j = index > 0 ? flat.FindLastIndex(index - 1, x => x.W.StartMs is not null) : -1;
            if (j >= 0)
                flat[j].W.EndMs = DerivedEnd(lines, j, _opt);
        }

        private void DoClearWord()
        {
            var flat = FlatL(_lines);
            if (flat.Count == 0)
                return;
            var idx = _rnd.Next(flat.Count);
            var wasSynced = flat[idx].W.StartMs is not null;
            var expected = Clone(_lines);
            if (wasSynced)
                ApplyClearWord(expected, idx);
            _log.Add($"ClearWord #{idx} (sincronizada={wasSynced})");
            var result = LyricsTiming.ClearWord(_lines, Ref(_lines, idx), _opt);
            if (result != wasSynced)
                Fail($"ClearWord devolvió {result} para una palabra {(wasSynced ? "sincronizada" : "sin sincronizar")}");
            if (!Snap(expected).SequenceEqual(Snap(_lines)))
                Fail($"ClearWord #{idx} dejó {Render(_lines)} y el oráculo espera {Render(expected)}");
        }

        private void DoClearFrom()
        {
            var flat = FlatL(_lines);
            if (flat.Count == 0)
                return;
            var expected = Clone(_lines);
            if (_rnd.Next(12) == 0)
            {
                var count = Synced(_lines);
                _log.Add("ClearAll");
                var all = LyricsTiming.ClearAll(_lines);
                if (all != count || Synced(_lines) != 0 || FlatL(_lines).Any(x => x.W.EndMs is not null))
                    Fail($"ClearAll devolvió {all} y había {count} sincronizadas");
                return;
            }

            var idx = _rnd.Next(flat.Count);
            var ef = FlatL(expected);
            var cleared = 0;
            for (var i = idx; i < ef.Count; i++)
            {
                if (ef[i].W.StartMs is not null)
                    cleared++;
                ef[i].W.StartMs = null;
                ef[i].W.EndMs = null;
            }

            if (cleared > 0)
            {
                var j = idx > 0 ? ef.FindLastIndex(idx - 1, x => x.W.StartMs is not null) : -1;
                if (j >= 0)
                    ef[j].W.EndMs = DerivedEnd(expected, j, _opt);
            }

            _log.Add($"ClearFrom #{idx} (sincronizadas={cleared})");
            var result = LyricsTiming.ClearFrom(_lines, Ref(_lines, idx), _opt);
            if (result != cleared)
                Fail($"ClearFrom devolvió {result} y el oráculo cuenta {cleared}");
            if (!Snap(expected).SequenceEqual(Snap(_lines)))
                Fail($"ClearFrom #{idx} dejó {Render(_lines)} y el oráculo espera {Render(expected)}");
        }

        // ---------- Sesión ----------

        private void DoSession()
        {
            var r = _rnd.Next(100);
            if (!_running)
            {
                if (r < 15)
                {
                    _log.Add("Tap sin sesión");
                    Assert.Throws<InvalidOperationException>(() => _session.Tap(100));
                    Assert.Throws<InvalidOperationException>(() => _session.Undo());
                    return;
                }

                var pos = _rnd.Next(-100, (_opt.DurationMs > 0 ? _opt.DurationMs : 60000) + 500);
                var userChoice = _rnd.Next(2) == 0;
                var expectedPlan = LyricsTiming.PlanStart(_lines, pos, userChoice, _opt);
                var before = Snap(_lines);
                var plan = _session.Begin(pos, userChoice);
                _log.Add($"Begin pos={pos} user={userChoice} -> {plan.Outcome}/{plan.StartMs}");
                if (plan != expectedPlan)
                    Fail($"Begin devolvió {plan} y PlanStart {expectedPlan}");
                if (!before.SequenceEqual(Snap(_lines)))
                    Fail("Begin/PlanStart modificó la hoja");
                if (plan.Outcome == SyncStartOutcome.Ready)
                {
                    if (plan.StartMs < 0 || plan.Word != LyricsTiming.FindNextToMark(_lines))
                        Fail($"plan Ready incoherente: {plan}");
                    _running = true;
                    _armed = true;
                }

                return;
            }

            var next = LyricsTiming.FindNextToMark(_lines);
            if (next is null)
            {
                _log.Add("Stop (sin siguiente)");
                _session.Stop();
                _running = false;
                return;
            }

            if (r < 8)
            {
                _log.Add("Begin con sesión en marcha");
                Assert.Throws<InvalidOperationException>(() => _session.Begin(0, false));
            }
            else if (r < 18)
            {
                _log.Add("Stop");
                _session.Stop();
                _session.Stop();
                _running = false;
            }
            else if (r < 30)
            {
                var raw = _rnd.Next(0, (_opt.DurationMs > 0 ? _opt.DurationMs : 60000) + 500);
                var expected = _running && LyricsTiming.HasPassedMarkWindow(_lines, Math.Max(0, raw - _latency));
                var flat = FlatL(_lines);
                var k = flat.FindIndex(x => x.W.StartMs is null);
                var c = flat.FindIndex(k + 1, x => x.W.StartMs is not null);
                var oracle = c >= 0 && Math.Max(0, raw - _latency) > flat[c].W.StartMs!.Value - 50;
                _log.Add($"HasPassedWindow raw={raw}");
                if (_session.HasPassedWindow(raw) != oracle || expected != oracle)
                    Fail($"HasPassedWindow({raw}) incorrecto; oráculo {oracle}");
            }
            else if (r < 45)
            {
                DoUndo();
            }
            else
            {
                var raw = PickTime() + _latency + 20;
                var queue = new[] { 0, 0, 10, 19, 20, 100, 500, 501 }[_rnd.Next(8)];
                var t = Math.Max(0, raw - (queue is >= 20 and <= 500 ? queue : 0) - _latency);
                var before = Clone(_lines);
                var result = _session.Tap(raw, queue);
                CheckMark(before, t, _armed, result, $"Tap(raw={raw},q={queue})");
                if (result.IsAccepted)
                {
                    _armed = false;
                    if (LyricsTiming.FindNextToMark(_lines) is null)
                        _running = false;
                }
            }
        }

        private void DoUndo()
        {
            var flat = FlatL(_lines);
            var k = flat.FindIndex(x => x.W.StartMs is null);
            var before = Clone(_lines);
            var startOfU = k > 0 ? flat[k - 1].W.StartMs!.Value : 0;
            var result = _session.Undo();
            _log.Add($"Undo (k={k}) -> {(result is null ? "null" : result.ToString())}");
            if (k == 0)
            {
                if (result is not null || !Snap(before).SequenceEqual(Snap(_lines)))
                    Fail("Undo sin palabra anterior debía devolver null sin cambios");
                return;
            }

            var u = k - 1;
            Undos++;
            var expected = Clone(before);
            ApplyClearWord(expected, u);
            if (result != new SyncUndo(Ref(_lines, u), Math.Max(0, startOfU - 2000)))
                Fail($"Undo devolvió {result}; esperado ({Ref(_lines, u)}, {Math.Max(0, startOfU - 2000)})");
            if (!Snap(expected).SequenceEqual(Snap(_lines)))
                Fail($"Undo dejó {Render(_lines)} y el oráculo espera {Render(expected)}");
            _armed = true;
        }

        // ---------- Mezcla ----------

        private string Mutate(out int edits)
        {
            var model = _lines.Where(l => l.Words.Count > 0)
                .Select(l => (Stanza: l.StartsStanza, Words: l.Words.Select(w => w.Text).ToList()))
                .ToList();
            edits = 0;
            var wanted = _rnd.Next(0, 4);
            for (var e = 0; e < wanted; e++)
            {
                if (model.Count == 0)
                {
                    model.Add((true, [RandomWord()]));
                    edits++;
                    continue;
                }

                var li = _rnd.Next(model.Count);
                var words = model[li].Words;
                switch (_rnd.Next(8))
                {
                    case 0:
                        words[_rnd.Next(words.Count)] = RandomWord();
                        break;
                    case 1:
                        {
                            var wi = _rnd.Next(words.Count);
                            words[wi] = Typo(words[wi]);
                            break;
                        }
                    case 2:
                        words.RemoveAt(_rnd.Next(words.Count));
                        if (words.Count == 0)
                            model.RemoveAt(li);
                        break;
                    case 3:
                        words.Insert(_rnd.Next(words.Count + 1), RandomWord());
                        break;
                    case 4:
                        if (words.Count >= 2)
                        {
                            var at = _rnd.Next(1, words.Count);
                            var tail = words.GetRange(at, words.Count - at);
                            words.RemoveRange(at, words.Count - at);
                            model.Insert(li + 1, (false, tail));
                        }
                        else
                            continue;
                        break;
                    case 5:
                        if (li + 1 < model.Count)
                        {
                            words.AddRange(model[li + 1].Words);
                            model.RemoveAt(li + 1);
                        }
                        else
                            continue;
                        break;
                    case 6:
                        model.RemoveAt(li);
                        break;
                    default:
                        model.Insert(_rnd.Next(model.Count + 1), (_rnd.Next(3) == 0,
                            Enumerable.Range(0, _rnd.Next(1, 4)).Select(_ => RandomWord()).ToList()));
                        break;
                }

                edits++;
            }

            var sb = new System.Text.StringBuilder();
            for (var i = 0; i < model.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                    if (model[i].Stanza)
                        sb.Append('\n');
                }

                sb.Append(string.Join(' ', model[i].Words));
            }

            return sb.ToString();
        }

        private string Typo(string word)
        {
            if (word.Length < 3)
                return word + "s";
            var chars = word.ToCharArray();
            var i = _rnd.Next(chars.Length - 1);
            switch (_rnd.Next(3))
            {
                case 0:
                    (chars[i], chars[i + 1]) = (chars[i + 1], chars[i]);
                    return new string(chars);
                case 1:
                    return word.Remove(i, 1);
                default:
                    chars[i] = 'x';
                    return new string(chars);
            }
        }

        private void DoMerge()
        {
            var text = Mutate(out var edits);
            var edited = LyricsParser.Parse(text);
            var curSnap = Snap(_lines);
            var curFlags = _lines.Select(l => l.StartsStanza).ToList();
            var edSnap = Snap(edited);
            var curStarts = FlatL(_lines).Where(x => x.W.StartMs is not null).Select(x => x.W.StartMs!.Value).ToList();
            var syncedCur = curStarts.Count;
            _log.Add($"Merge edits={edits} text='{text.Replace("\n", "/")}'");

            var current = _lines;
            var res = LyricsMerge.Merge(current, edited, _opt);

            if (!curSnap.SequenceEqual(Snap(current)) || !curFlags.SequenceEqual(current.Select(l => l.StartsStanza)))
                Fail("Merge modificó la hoja actual");
            if (!edSnap.SequenceEqual(Snap(edited)))
                Fail("Merge modificó la hoja editada");
            if (res.Lines.Count != edited.Count)
                Fail($"Merge devolvió {res.Lines.Count} líneas y la editada tiene {edited.Count}");
            for (var i = 0; i < edited.Count; i++)
            {
                if (res.Lines[i].StartsStanza != edited[i].StartsStanza
                    || !res.Lines[i].Words.Select(w => w.Text).SequenceEqual(edited[i].Words.Select(w => w.Text), StringComparer.Ordinal))
                    Fail($"Merge cambió la estructura o el texto de la línea {i}");
            }

            var problem = NormalForm.Check(res.Lines);
            if (problem is not null)
                Fail($"el resultado de Merge no está en forma normal: {problem}; resultado {Render(res.Lines)}");
            if (res.PreservedSyncedWords + res.LostSyncedWords != syncedCur)
                Fail($"Preservadas {res.PreservedSyncedWords} + perdidas {res.LostSyncedWords} != {syncedCur} sincronizadas actuales");
            if (Synced(res.Lines) != res.PreservedSyncedWords)
                Fail($"el resultado tiene {Synced(res.Lines)} sincronizadas y PreservedSyncedWords es {res.PreservedSyncedWords}");

            var resStarts = FlatL(res.Lines).Where(x => x.W.StartMs is not null).Select(x => x.W.StartMs!.Value).ToList();
            var j = 0;
            foreach (var start in resStarts)
            {
                while (j < curStarts.Count && curStarts[j] != start)
                    j++;
                if (j == curStarts.Count)
                    Fail($"un inicio del resultado ({start}) no es una subsecuencia de los inicios actuales [{string.Join(",", curStarts)}] -> [{string.Join(",", resStarts)}]");
                j++;
            }

            var unchanged = current.Count == edited.Count
                && current.Zip(edited).All(p => p.First.StartsStanza == p.Second.StartsStanza
                    && p.First.Words.Select(w => w.Text).SequenceEqual(p.Second.Words.Select(w => w.Text), StringComparer.Ordinal));
            if (res.IsUnchanged != unchanged)
                Fail($"IsUnchanged es {res.IsUnchanged} y el oráculo dice {unchanged}");

            var again = LyricsMerge.Merge(current, edited, _opt);
            if (!Snap(again.Lines).SequenceEqual(Snap(res.Lines)) || again.PreservedSyncedWords != res.PreservedSyncedWords
                || again.LostSyncedWords != res.LostSyncedWords)
                Fail("Merge no es determinista");

            if (edits == 0 && !Snap(res.Lines).SequenceEqual(curSnap))
                Fail($"una mezcla sin ediciones cambió los tiempos: {Render(res.Lines)}");

            Merges++;
            if (res.PreservedSyncedWords > 0) MergesKeeping++;
            if (res.LostSyncedWords > 0) MergesLosing++;
            _lines = res.Lines;
            NewSession();
        }
    }
}
