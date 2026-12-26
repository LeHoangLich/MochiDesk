import { describe, expect, it } from "vitest";
import { createHandler, type Env } from "../src/index";
import { InMemoryQuotaStore } from "../src/rateLimit";

function createMockGeminiFetch(category: "Work" | "Distraction", reason: string): typeof fetch {
  return async () =>
    new Response(
      JSON.stringify({
        candidates: [
          {
            content: {
              parts: [{ text: JSON.stringify({ category, reason }) }]
            }
          }
        ]
      }),
      { status: 200, headers: { "Content-Type": "application/json" } }
    );
}

describe("mochi-ai-proxy worker", () => {
  it("returns 200 ok on GET /health", async () => {
    const handler = createHandler();
    const res = await handler.fetch(new Request("https://proxy.local/health"), {});
    expect(res.status).toBe(200);
    expect(await res.json()).toEqual({ status: "ok" });
  });

  it("classifies valid ambiguous payload via Gemini and decrements daily quota", async () => {
    const store = new InMemoryQuotaStore();
    const handler = createHandler({
      quotaStore: store,
      fetchFn: createMockGeminiFetch("Work", "C# tutorial aligns with coding goal"),
      now: () => new Date("2026-12-26T10:00:00.000Z")
    });
    const env: Env = { GEMINI_API_KEY: "test-secret", DAILY_LIMIT_PER_DEVICE: "30" };

    const req = new Request("https://proxy.local/classify", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        deviceId: "device-12345678",
        focusGoal: "Code MochiDesk",
        processName: "msedge",
        sanitizedTitle: "YouTube - C# WPF Tutorial"
      })
    });

    const res = await handler.fetch(req, env);
    expect(res.status).toBe(200);
    expect(await res.json()).toEqual({
      category: "Work",
      reason: "C# tutorial aligns with coding goal",
      remainingQuota: 29
    });
  });

  it("returns 400 when payload fields are missing or exceed max length", async () => {
    const handler = createHandler({ quotaStore: new InMemoryQuotaStore() });
    const env: Env = { GEMINI_API_KEY: "test-secret" };

    const badReq = new Request("https://proxy.local/classify", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        deviceId: "short",
        processName: "msedge",
        sanitizedTitle: "A".repeat(200)
      })
    });

    const res = await handler.fetch(badReq, env);
    expect(res.status).toBe(400);
  });

  it("returns 429 after 30 requests per device per UTC day while allowing other devices", async () => {
    const store = new InMemoryQuotaStore();
    const handler = createHandler({
      quotaStore: store,
      fetchFn: createMockGeminiFetch("Distraction", "Entertainment video"),
      now: () => new Date("2026-12-26T10:00:00.000Z")
    });
    const env: Env = { GEMINI_API_KEY: "test-secret", DAILY_LIMIT_PER_DEVICE: "30" };

    const makeReq = (deviceId: string) =>
      new Request("https://proxy.local/classify", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          deviceId,
          focusGoal: "Write report",
          processName: "chrome",
          sanitizedTitle: "YouTube - Funny Cats"
        })
      });

    for (let i = 0; i < 30; i++) {
      const okRes = await handler.fetch(makeReq("device-alpha-01"), env);
      expect(okRes.status).toBe(200);
    }

    const blockedRes = await handler.fetch(makeReq("device-alpha-01"), env);
    expect(blockedRes.status).toBe(429);

    const otherDeviceRes = await handler.fetch(makeReq("device-beta-002"), env);
    expect(otherDeviceRes.status).toBe(200);
  });

  it("returns 503 when GEMINI_API_KEY is not configured", async () => {
    const handler = createHandler({ quotaStore: new InMemoryQuotaStore() });
    const req = new Request("https://proxy.local/classify", {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({
        deviceId: "device-12345678",
        focusGoal: "Work",
        processName: "msedge",
        sanitizedTitle: "YouTube"
      })
    });

    const res = await handler.fetch(req, {});
    expect(res.status).toBe(503);
  });
});
