-- KEYS[1]: the API key's entry. ARGV: limit, unique request id.
-- Returns the remaining budget, or -1 when over the limit.
local key, limit, id = KEYS[1], tonumber(ARGV[1]), ARGV[2]

local time = redis.call('TIME')
local now = time[1] * 1000000 + time[2]
-- Joining a number to text would round it to 14 digits.
local nowText = string.format('%.0f', now)

-- Entries later than now mean the clock was set back: without this the key could stay blocked.
for _, member in ipairs(redis.call('ZRANGEBYSCORE', key, '(' .. nowText, '+inf')) do
    redis.call('ZADD', key, nowText, member)
end

redis.call('ZREMRANGEBYSCORE', key, '-inf', string.format('%.0f', now - 1000000))

local count = redis.call('ZCARD', key)
if count >= limit then
    return -1
end

redis.call('ZADD', key, nowText, id)
redis.call('PEXPIRE', key, 2000)
return limit - count - 1
