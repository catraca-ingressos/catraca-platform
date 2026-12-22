using StackExchange.Redis;

namespace SeatLockSpike.Strategies;

public sealed class RedisLockStrategy(IDatabase redis, ISeatLockStrategy databaseGuard) : ISeatLockStrategy
{
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(5);

    // Compare-and-delete: if our lock expired and another request took it, we must not release theirs.
    private const string ReleaseLockScript = """
        if redis.call('get', KEYS[1]) == ARGV[1] then
            return redis.call('del', KEYS[1])
        end
        return 0
        """;

    public string Name => $"redis-lock + {databaseGuard.Name}";

    public async Task<bool> TryReserveSeatAsync(Guid seatId, Guid buyerId)
    {
        RedisKey lockKey = $"seat-lock:{seatId}";
        RedisValue lockOwner = buyerId.ToString();

        bool isLockAcquired = await redis.StringSetAsync(lockKey, lockOwner, LockTtl, When.NotExists);
        if (!isLockAcquired)
        {
            return false;
        }

        try
        {
            return await databaseGuard.TryReserveSeatAsync(seatId, buyerId);
        }
        finally
        {
            await redis.ScriptEvaluateAsync(ReleaseLockScript, [lockKey], [lockOwner]);
        }
    }
}