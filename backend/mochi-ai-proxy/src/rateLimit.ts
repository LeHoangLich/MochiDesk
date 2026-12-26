export interface QuotaStore {
  get(key: string): Promise<string | null>;
  put(key: string, value: string, options?: { expirationTtl?: number }): Promise<void>;
}

export interface QuotaCheckResult {
  allowed: boolean;
  remaining: number;
  used: number;
}

/**
 * In-memory fallback quota store for local dev / unit tests when QUOTA_KV is not bound.
 */
export class InMemoryQuotaStore implements QuotaStore {
  private readonly store = new Map<string, string>();

  async get(key: string): Promise<string | null> {
    return this.store.get(key) ?? null;
  }

  async put(key: string, value: string): Promise<void> {
    this.store.set(key, value);
  }
}

export async function consumeDailyQuota(
  store: QuotaStore,
  deviceId: string,
  dailyLimit: number,
  now: Date = new Date()
): Promise<QuotaCheckResult> {
  const utcDate = now.toISOString().slice(0, 10);
  const key = `quota:${utcDate}:${deviceId}`;

  const rawCount = await store.get(key);
  const currentUsed = rawCount ? Number.parseInt(rawCount, 10) : 0;
  const safeUsed = Number.isFinite(currentUsed) && currentUsed > 0 ? currentUsed : 0;

  if (safeUsed >= dailyLimit) {
    return {
      allowed: false,
      remaining: 0,
      used: safeUsed
    };
  }

  const nextUsed = safeUsed + 1;
  await store.put(key, String(nextUsed), { expirationTtl: 90_000 });

  return {
    allowed: true,
    remaining: Math.max(0, dailyLimit - nextUsed),
    used: nextUsed
  };
}
