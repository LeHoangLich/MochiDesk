import { classifyWithGemini, type ClassifyOutput } from "./geminiClient";
import { consumeDailyQuota, InMemoryQuotaStore, type QuotaStore } from "./rateLimit";

export interface Env {
  GEMINI_API_KEY?: string;
  GEMINI_MODEL?: string;
  DAILY_LIMIT_PER_DEVICE?: string;
  QUOTA_KV?: QuotaStore;
}

export interface WorkerDeps {
  quotaStore?: QuotaStore;
  fetchFn?: typeof fetch;
  now?: () => Date;
}

interface ClassifyRequestPayload {
  deviceId?: unknown;
  focusGoal?: unknown;
  processName?: unknown;
  sanitizedTitle?: unknown;
}

const defaultInMemoryQuota = new InMemoryQuotaStore();

export function createHandler(deps: WorkerDeps = {}) {
  return {
    async fetch(request: Request, env: Env): Promise<Response> {
      const url = new URL(request.url);

      if (request.method === "GET" && url.pathname === "/health") {
        return jsonResponse({ status: "ok" }, 200);
      }

      if (request.method !== "POST" || url.pathname !== "/classify") {
        return jsonResponse({ error: "Not found" }, 404);
      }

      let payload: ClassifyRequestPayload;
      try {
        payload = (await request.json()) as ClassifyRequestPayload;
      } catch {
        return jsonResponse({ error: "Invalid JSON body" }, 400);
      }

      const validated = validatePayload(payload);
      if (!validated.ok) {
        return jsonResponse({ error: validated.error }, 400);
      }

      const apiKey = env.GEMINI_API_KEY?.trim();
      if (!apiKey) {
        return jsonResponse({ error: "AI service not configured" }, 503);
      }

      const limitRaw = Number.parseInt(env.DAILY_LIMIT_PER_DEVICE ?? "30", 10);
      const dailyLimit = Number.isFinite(limitRaw) && limitRaw > 0 ? limitRaw : 30;
      const store = deps.quotaStore ?? env.QUOTA_KV ?? defaultInMemoryQuota;
      const now = deps.now ? deps.now() : new Date();

      const quota = await consumeDailyQuota(store, validated.data.deviceId, dailyLimit, now);
      if (!quota.allowed) {
        return jsonResponse(
          { error: "Daily device quota exceeded", remainingQuota: 0 },
          429
        );
      }

      const model = env.GEMINI_MODEL?.trim() || "gemini-2.5-flash-lite";
      try {
        const result: ClassifyOutput = await classifyWithGemini(
          {
            focusGoal: validated.data.focusGoal,
            processName: validated.data.processName,
            sanitizedTitle: validated.data.sanitizedTitle
          },
          apiKey,
          model,
          deps.fetchFn ?? fetch
        );

        return jsonResponse(
          {
            category: result.category,
            reason: result.reason,
            remainingQuota: quota.remaining
          },
          200
        );
      } catch {
        return jsonResponse({ error: "Upstream AI request failed" }, 502);
      }
    }
  };
}

function validatePayload(payload: ClassifyRequestPayload):
  | { ok: true; data: { deviceId: string; focusGoal: string; processName: string; sanitizedTitle: string } }
  | { ok: false; error: string } {
  if (typeof payload.deviceId !== "string" || payload.deviceId.trim().length < 8 || payload.deviceId.trim().length > 64) {
    return { ok: false, error: "Invalid deviceId (expected 8..64 chars)" };
  }

  if (typeof payload.processName !== "string" || payload.processName.trim().length === 0 || payload.processName.trim().length > 60) {
    return { ok: false, error: "Invalid processName (expected 1..60 chars)" };
  }

  if (typeof payload.sanitizedTitle !== "string" || payload.sanitizedTitle.trim().length === 0 || payload.sanitizedTitle.trim().length > 160) {
    return { ok: false, error: "Invalid sanitizedTitle (expected 1..160 chars)" };
  }

  const focusGoal = typeof payload.focusGoal === "string" ? payload.focusGoal.trim() : "";
  if (focusGoal.length > 160) {
    return { ok: false, error: "Invalid focusGoal (max 160 chars)" };
  }

  return {
    ok: true,
    data: {
      deviceId: payload.deviceId.trim(),
      focusGoal,
      processName: payload.processName.trim(),
      sanitizedTitle: payload.sanitizedTitle.trim()
    }
  };
}

function jsonResponse(body: unknown, status: number): Response {
  return new Response(JSON.stringify(body), {
    status,
    headers: { "Content-Type": "application/json; charset=utf-8" }
  });
}

export default createHandler();
