export type AiCategory = "Work" | "Distraction";

export interface ClassifyInput {
  focusGoal: string;
  processName: string;
  sanitizedTitle: string;
}

export interface ClassifyOutput {
  category: AiCategory;
  reason: string;
}

interface GeminiResponse {
  candidates?: Array<{
    content?: {
      parts?: Array<{ text?: string }>;
    };
  }>;
}

export async function classifyWithGemini(
  input: ClassifyInput,
  apiKey: string,
  model: string,
  fetchFn: typeof fetch = fetch
): Promise<ClassifyOutput> {
  const prompt = [
    "Classify whether the user's current computer window is Work or Distraction relative to their focus goal.",
    `Focus goal: ${input.focusGoal || "(general productivity)"}`,
    `App process: ${input.processName}`,
    `Sanitized window title: ${input.sanitizedTitle}`,
    'Return strict JSON: {"category":"Work"|"Distraction","reason":"short reason under 15 words"}'
  ].join("\n");

  const endpoint = `https://generativelanguage.googleapis.com/v1beta/models/${encodeURIComponent(model)}:generateContent?key=${encodeURIComponent(apiKey)}`;

  const response = await fetchFn(endpoint, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({
      contents: [{ parts: [{ text: prompt }] }],
      generationConfig: {
        temperature: 0,
        maxOutputTokens: 80,
        responseMimeType: "application/json"
      }
    })
  });

  if (!response.ok) {
    throw new Error(`Upstream Gemini error: ${response.status}`);
  }

  const data = (await response.json()) as GeminiResponse;
  const rawText = data.candidates?.[0]?.content?.parts?.[0]?.text;
  if (!rawText) {
    throw new Error("Empty Gemini response");
  }

  const parsed = JSON.parse(rawText) as Partial<ClassifyOutput>;
  const category: AiCategory = parsed.category === "Distraction" ? "Distraction" : "Work";
  const reason = typeof parsed.reason === "string" && parsed.reason.trim().length > 0
    ? parsed.reason.trim().slice(0, 120)
    : "AI classification";

  return { category, reason };
}
