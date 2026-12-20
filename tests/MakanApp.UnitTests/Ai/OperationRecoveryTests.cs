using MakanApp.Application.Ai;
using MakanApp.Domain.Commerce;
using Xunit;

namespace MakanApp.UnitTests.Ai;

public sealed class OperationRecoveryTests
{
    private static readonly DateTime Start = new(2026, 12, 12, 0, 0, 0, DateTimeKind.Utc);
    private readonly Guid _conversation = Guid.NewGuid();
    private readonly Guid _operation = Guid.NewGuid();
    private UsageReservation NewReservation()
    {
        var user = Guid.NewGuid();
        return UsageReservation.CreateUnmetered(user, CommerceContextType.Personal, user, _operation, new byte[32], Start);
    }

    [Fact]
    public void LiveExecutionCannotBeDispatchedTwiceOrConfirmCancellationByItself()
    {
        var activity = new AiOperationActivity();
        using var cancel = new CancellationTokenSource();
        var reservation = NewReservation();
        AiOperationReceipt Read() => AiOperationRecovery.Read(_operation, _conversation, Start, null, null, reservation, activity, Start.AddDays(8));
        using (var execution = activity.Begin(reservation.Id, cancel.Token))
        {
            Assert.Null(Read().ReceiptExpiresAtUtc);
            Assert.Equal(AiOperationStatus.Pending, Read().Status);
            Assert.Throws<InvalidOperationException>(() => activity.Begin(reservation.Id, default));
            execution.Dispatch();
            Assert.Throws<InvalidOperationException>(execution.Dispatch);
            Assert.Equal(AiOperationStatus.Processing, Read().Status);
            cancel.Cancel();
            Assert.Equal(AiOperationStatus.CancellationRequested, Read().Status);
            Assert.False(Read().CanRetry);
        }
        Assert.Null(activity.Observe(reservation.Id));
        Assert.Equal(AiInvocationErrorCodes.NotFound, Assert.Throws<AiServiceException>(Read).Code);
    }

    [Theory]
    [InlineData(UsageReservationStatus.Reserved)]
    [InlineData(UsageReservationStatus.Consumed)]
    [InlineData(UsageReservationStatus.Unknown)]
    public void RecordedPairWinsEvenWhenReservationIsNotFinalOrCancellationIsLate(UsageReservationStatus status)
    {
        var reservation = NewReservation();
        var activity = new AiOperationActivity();
        using var cancel = new CancellationTokenSource();
        using var execution = activity.Begin(reservation.Id, cancel.Token);
        execution.Dispatch();
        if (status != UsageReservationStatus.Reserved) reservation.Finalize(status, "test", Start);
        cancel.Cancel();
        var committed = Start.AddHours(1);
        var receipt = AiOperationRecovery.Read(_operation, _conversation, Start, committed, Guid.NewGuid(),
            reservation, activity, Start.AddDays(7));
        Assert.Equal(AiOperationStatus.Completed, receipt.Status);
        Assert.True(receipt.ResultAvailable);
        Assert.False(receipt.CanCancel);
        Assert.Equal(committed.AddDays(7), receipt.ReceiptExpiresAtUtc);
    }

    [Theory]
    [InlineData(UsageReservationStatus.Reserved, AiOperationStatus.Unknown)]
    [InlineData(UsageReservationStatus.Unknown, AiOperationStatus.Unknown)]
    [InlineData(UsageReservationStatus.Consumed, AiOperationStatus.Unknown)]
    [InlineData(UsageReservationStatus.Released, AiOperationStatus.Failed)]
    public void MissingPairNeverRevealsResultOrEnablesReplay(UsageReservationStatus status, AiOperationStatus expected)
    {
        var reservation = NewReservation();
        if (status != UsageReservationStatus.Reserved) reservation.Finalize(status, "test", Start);
        var receipt = AiOperationRecovery.Read(_operation, _conversation, Start, Start, null, reservation, null, Start);
        Assert.Equal(expected, receipt.Status);
        Assert.Null(receipt.ConversationId);
        Assert.Null(receipt.CompletedAtUtc);
        Assert.False(receipt.ResultAvailable);
        Assert.False(receipt.CanRetry);
    }
}
