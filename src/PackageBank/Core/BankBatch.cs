using System;
using System.Collections.Generic;

namespace PackageBank.Core;

/// <summary>How a batch ended: how many packages moved, and the first reason one did not.</summary>
public sealed record BatchResult(bool IsTakeOut, int Moved, BankOutcome? Refused);

/// <summary>
/// Several packages banked or taken out from one press, one a frame, so a long list never makes the game stutter. A
/// package that cannot go in (its shelf is full, or it is being carried) is left out and the rest go on. With no free
/// yard spot left, or away from home, nothing after it could work either, so the batch stops there.
/// </summary>
public sealed class BankBatch
{
    private readonly bool _isTakeOut;
    private readonly Queue<long> _left;
    private int _moved;
    private BankOutcome? _refused;

    private BankBatch(bool isTakeOut, IEnumerable<long> ids)
    {
        _isTakeOut = isTakeOut;
        _left = new Queue<long>(ids);
    }

    public static BankBatch Store(IEnumerable<long> packageIds) => new(isTakeOut: false, packageIds);

    /// <summary>The ids are bank slots.</summary>
    public static BankBatch TakeOut(IEnumerable<long> slots) => new(isTakeOut: true, slots);

    /// <summary>Moves the next package. Null while there are more, else how it all went.</summary>
    public BatchResult? Step(IBankGame game, BankLimits limits)
    {
        if (_left.TryDequeue(out var id))
        {
            var outcome = _isTakeOut ? BankRun.TakeOut(game, (int)id) : BankRun.Store(game, limits, id);

            if (outcome is BankOutcome.Stored or BankOutcome.TakenOut) _moved++;
            else _refused ??= outcome;

            if (outcome is BankOutcome.NoSpot or BankOutcome.NotHome or BankOutcome.NoGame or BankOutcome.Failed) _left.Clear();
        }

        return _left.Count > 0 ? null : new BatchResult(_isTakeOut, _moved, _refused);
    }
}
