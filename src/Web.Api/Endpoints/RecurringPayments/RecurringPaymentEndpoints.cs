using Application.Abstractions.Messaging;
using Application.RecurringPayments;
using Application.RecurringPayments.Data;
using Microsoft.Extensions.Localization;
using SharedKernel;
using Web.Api.Infrastructure;
using Web.Api.Middleware;

namespace Web.Api.Endpoints.RecurringPayments;

internal sealed class GetRecurringPayments : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/recurring-payments", async (
            IQueryHandler<GetRecurringPaymentsQuery, List<RecurringPaymentResponse>> handler,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken cancellationToken) =>
        {
            Result<List<RecurringPaymentResponse>> result = await handler.Handle(
                new GetRecurringPaymentsQuery(), cancellationToken);

            return result.ToHttpResult(localizer, Results.Ok);
        }).RequireAuthorization();
    }
}

internal sealed class CreateRecurringPayment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/recurring-payments", async (
            CreateRecurringPaymentCommand command,
            ICommandHandler<CreateRecurringPaymentCommand, Guid> handler,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await handler.Handle(command, cancellationToken);

            return result.ToHttpResult(
                localizer,
                id => Results.Created($"/recurring-payments/{id}", new { id }));
        }).RequireAuthorization();
    }
}

internal sealed class UpdateRecurringPayment : IEndpoint
{
    internal sealed record UpdateRecurringPaymentRequest(
        string Name,
        Guid? CategoryId,
        Guid? SubCategoryId,
        decimal Amount,
        bool IsVariable,
        int DayOfMonth,
        string? PaymentMethod = null,
        string? Bank = null,
        string? Note = null,
        bool IsActive = true,
        string? StartPeriod = null,
        string? SavingsBank = null,
        Guid? AccountId = null,
        string? Cycle = null);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPut("/recurring-payments/{id:guid}", async (
            Guid id,
            UpdateRecurringPaymentRequest request,
            ICommandHandler<UpdateRecurringPaymentCommand> handler,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken cancellationToken) =>
        {
            Result result = await handler.Handle(
                new UpdateRecurringPaymentCommand(
                    id,
                    request.Name,
                    request.CategoryId,
                    request.SubCategoryId,
                    request.Amount,
                    request.IsVariable,
                    request.DayOfMonth,
                    request.PaymentMethod,
                    request.Bank,
                    request.Note,
                    request.IsActive,
                    request.StartPeriod,
                    request.SavingsBank,
                    request.AccountId,
                    request.Cycle),
                cancellationToken);

            return result.ToHttpResult(localizer);
        }).RequireAuthorization();
    }
}

internal sealed class DeleteRecurringPayment : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("/recurring-payments/{id:guid}", async (
            Guid id,
            ICommandHandler<DeleteRecurringPaymentCommand> handler,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken cancellationToken) =>
        {
            Result result = await handler.Handle(new DeleteRecurringPaymentCommand(id), cancellationToken);

            return result.ToHttpResult(localizer);
        }).RequireAuthorization();
    }
}

internal sealed class GetRecurringSchedule : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/recurring-payments/schedule", async (
            string? month,
            IQueryHandler<GetRecurringScheduleQuery, List<RecurringScheduleItemResponse>> handler,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken cancellationToken) =>
        {
            Result<List<RecurringScheduleItemResponse>> result = await handler.Handle(
                new GetRecurringScheduleQuery(month ?? string.Empty), cancellationToken);

            return result.ToHttpResult(localizer, Results.Ok);
        }).RequireAuthorization();
    }
}

internal sealed class GetRecurringPaymentRecords : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapGet("/recurring-payments/{id:guid}/records", async (
            Guid id,
            IQueryHandler<GetRecurringPaymentRecordsQuery, List<RecurringPaymentRecordResponse>> handler,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken cancellationToken) =>
        {
            Result<List<RecurringPaymentRecordResponse>> result = await handler.Handle(
                new GetRecurringPaymentRecordsQuery(id), cancellationToken);

            return result.ToHttpResult(localizer, Results.Ok);
        }).RequireAuthorization();
    }
}

internal sealed class CreateRecurringPaymentRecord : IEndpoint
{
    internal sealed record CreateRecurringPaymentRecordRequest(
        string Period,
        decimal Amount,
        DateOnly PaidDate,
        Guid? TransactionId = null);

    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapPost("/recurring-payments/{id:guid}/records", async (
            Guid id,
            CreateRecurringPaymentRecordRequest request,
            ICommandHandler<CreateRecurringPaymentRecordCommand, Guid> handler,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken cancellationToken) =>
        {
            Result<Guid> result = await handler.Handle(
                new CreateRecurringPaymentRecordCommand(
                    id, request.Period, request.Amount, request.PaidDate, request.TransactionId),
                cancellationToken);

            return result.ToHttpResult(
                localizer,
                recordId => Results.Created($"/recurring-payments/{id}/records/{recordId}", new { id = recordId }));
        }).RequireAuthorization();
    }
}

internal sealed class DeleteRecurringPaymentRecord : IEndpoint
{
    public void MapEndpoint(IEndpointRouteBuilder app)
    {
        app.MapDelete("/recurring-payments/records/{recordId:guid}", async (
            Guid recordId,
            ICommandHandler<DeleteRecurringPaymentRecordCommand> handler,
            IStringLocalizer<SharedResource> localizer,
            CancellationToken cancellationToken) =>
        {
            Result result = await handler.Handle(new DeleteRecurringPaymentRecordCommand(recordId), cancellationToken);

            return result.ToHttpResult(localizer);
        }).RequireAuthorization();
    }
}
