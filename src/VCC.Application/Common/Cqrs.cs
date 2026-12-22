using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace VCC.Application.Common;

/// <summary>Result type for commands that return nothing.</summary>
public readonly record struct Unit { public static readonly Unit Value = new(); }

/// <summary>A COMMAND changes state (write side). Handlers use <see cref="IWriteDbContext"/>.</summary>
public interface ICommand<TResult> { }

/// <summary>A QUERY only reads (read side). Handlers use <see cref="IReadDbContext"/> (no tracking, no SaveChanges).</summary>
public interface IQuery<TResult> { }

public interface ICommandHandler<in TCommand, TResult> where TCommand : ICommand<TResult>
{
    Task<TResult> Handle(TCommand command, CancellationToken ct);
}

public interface IQueryHandler<in TQuery, TResult> where TQuery : IQuery<TResult>
{
    Task<TResult> Handle(TQuery query, CancellationToken ct);
}

/// <summary>Single entry point used by API controllers and by other handlers (cross-module calls).</summary>
public interface IDispatcher
{
    Task<TResult> Send<TResult>(ICommand<TResult> command, CancellationToken ct = default);
    Task<TResult> Query<TResult>(IQuery<TResult> query, CancellationToken ct = default);
}

public sealed class Dispatcher(IServiceProvider sp) : IDispatcher
{
    private static readonly ConcurrentDictionary<Type, object> Wrappers = new();

    public Task<TResult> Send<TResult>(ICommand<TResult> command, CancellationToken ct = default)
    {
        var w = (CommandWrapper<TResult>)Wrappers.GetOrAdd(command.GetType(), t =>
            Activator.CreateInstance(typeof(CommandWrapper<,>).MakeGenericType(t, typeof(TResult)))!);
        return w.Handle(command, sp, ct);
    }

    public Task<TResult> Query<TResult>(IQuery<TResult> query, CancellationToken ct = default)
    {
        var w = (QueryWrapper<TResult>)Wrappers.GetOrAdd(query.GetType(), t =>
            Activator.CreateInstance(typeof(QueryWrapper<,>).MakeGenericType(t, typeof(TResult)))!);
        return w.Handle(query, sp, ct);
    }

    private abstract class CommandWrapper<TResult> { public abstract Task<TResult> Handle(object c, IServiceProvider sp, CancellationToken ct); }
    private sealed class CommandWrapper<TCommand, TResult> : CommandWrapper<TResult> where TCommand : ICommand<TResult>
    {
        public override Task<TResult> Handle(object c, IServiceProvider sp, CancellationToken ct)
            => sp.GetRequiredService<ICommandHandler<TCommand, TResult>>().Handle((TCommand)c, ct);
    }

    private abstract class QueryWrapper<TResult> { public abstract Task<TResult> Handle(object q, IServiceProvider sp, CancellationToken ct); }
    private sealed class QueryWrapper<TQuery, TResult> : QueryWrapper<TResult> where TQuery : IQuery<TResult>
    {
        public override Task<TResult> Handle(object q, IServiceProvider sp, CancellationToken ct)
            => sp.GetRequiredService<IQueryHandler<TQuery, TResult>>().Handle((TQuery)q, ct);
    }
}
