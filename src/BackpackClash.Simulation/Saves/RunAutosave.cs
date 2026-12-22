using BackpackClash.Simulation.Config;
using BackpackClash.Simulation.Sim;
using BackpackClash.Simulation.Snapshot;

namespace BackpackClash.Simulation.Saves;

public sealed record RunLoad(RunState? Run, string? Message = null, bool StorageFailure = false)
{
    public bool RequiresConfirmation => Run is { Over: false } || Run is null && Message != null;
    public bool CanRetry => StorageFailure;
}

/// <summary>One synchronous writer per local game. Only validated bytes can become a fallback.</summary>
public sealed class RunAutosave(IRunSaveStore store, GameConfigRoot config, PreparedProceduralTerritory prepared)
{
    private string? _good;
    private RunSave? _last;
    private bool _repair;
    private bool _blocked;
    private double _elapsed;
    public string? Error { get; private set; }

    public RunLoad Load()
    {
        _elapsed = 0;
        _good = null;
        _last = null;
        _blocked = _repair = false;
        Error = null;
        if (TryRead(SaveFile.Active, out var run, out var message, out var incompatible, out var storage))
            return new(run, null);
        if (incompatible)
        {
            _blocked = true;
            return new(null, message);
        }
        if (storage)
        {
            _blocked = true;
            return new(null, message, StorageFailure: true);
        }
        var failure = message;
        if (TryRead(SaveFile.Backup, out run, out message, out incompatible, out storage))
        {
            _repair = true;
            return new(run, $"Recovered backup. {failure ?? "Active save missing."}");
        }
        if (incompatible)
        {
            _blocked = true;
            return new(null, message);
        }
        if (storage)
        {
            _blocked = true;
            return new(null, message, StorageFailure: true);
        }
        if (failure != null)
        {
            _blocked = true;
            return new(null, failure);
        }
        return new(null, null);
    }

    private bool TryRead(
        SaveFile file,
        out RunState run,
        out string? message,
        out bool incompatible,
        out bool storage)
    {
        run = null!;
        message = null;
        incompatible = storage = false;
        try
        {
            var json = store.Read(file);
            if (json == null) return false;
            var save = RunSaveJson.Read(json);
            run = RunReconstruction.Restore(save, config, prepared);
            _last = save;
            _good = json;
            return true;
        }
        catch (IncompatibleSaveException ex)
        {
            incompatible = true;
            message = ex.Message;
            return false;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            storage = true;
            message = $"Cannot read run. {ex.Message}";
            return false;
        }
        catch (Exception)
        {
            message = "The run save is damaged or incomplete.";
            return false;
        }
    }

    public void Update(RunState run, double seconds, bool paused)
    {
        if (run.Phase != GameplayPhase.Battle || paused && Error == null) return;
        _elapsed += seconds;
        if (_elapsed >= 1.5) Save(run);
    }

    public bool Save(RunState run, bool replace = false)
    {
        _elapsed = 0;
        try
        {
            if (_blocked && !replace) throw new InvalidOperationException("Confirm replacement of the unreadable save.");
            var save = RunSave.Capture(run);
            var json = RunSaveJson.Write(save);
            if (_repair)
            {
                // Keep the sole verified copy intact even if the next write fails.
                store.Replace(SaveFile.Active, _good!, preserveDamaged: true);
                _repair = false;
            }
            if (_good != json)
            {
                var decoded = RunSaveJson.Read(json);
                if (_last != null) RunSaveValidation.CheckTransition(_last, decoded, replace);
                var validated = RunReconstruction.Validate(decoded, config, prepared);
                if (run.Commitment is { } commitment)
                {
                    // Validate both embedded cities before publishing a new encounter.
                    // Later checkpoints must match those bytes except for the tick.
                    if (_last?.Battle == null || _last.Phase == GameplayPhase.Settled)
                        SnapshotReconstruction.Restore(decoded.Battle!.Enemy, config, prepared);
                    if (run.Phase == GameplayPhase.Settled)
                        BattleReconstruction.ValidateSettlement(validated, decoded.Battle!, commitment);
                    else if (!commitment.IsCurrent(run))
                        throw new InvalidDataException("Stale battle checkpoint.");
                }
                var boundary = _last == null || _last.InstanceId != save.InstanceId ||
                    _last.Round != save.Round || _last.Phase != save.Phase;
                // Stage a phase-safe fallback before publishing active. Archive the prior boundary
                // for diagnostics only. A crash before active replacement leaves active authoritative.
                if (boundary && _good != null) store.Replace(SaveFile.Previous, _good);
                store.Replace(SaveFile.Backup, boundary ? json : _good!, preserveDamaged: _blocked);
                store.Replace(SaveFile.Active, json, preserveDamaged: _blocked);
                _good = json;
                _last = decoded;
                _blocked = false;
            }
            Error = null;
            return true;
        }
        catch (Exception ex)
        {
            Error = $"Could not save. {ex.Message}";
            return false;
        }
    }
}
