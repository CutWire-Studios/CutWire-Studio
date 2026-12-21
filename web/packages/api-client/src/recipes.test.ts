import { afterEach, describe, expect, it, vi } from "vitest"
import { recipes } from "./recipes"

afterEach(() => vi.unstubAllGlobals())

describe("recipes client", () => {
  it("lists the recipe library", async () => {
    const body = { available: false, repo: null, recipes: [] }
    const f = vi.fn().mockResolvedValue(new Response(JSON.stringify(body), { status: 200, headers: { "Content-Type": "application/json" } }))
    vi.stubGlobal("fetch", f)

    expect(await recipes.list()).toEqual(body)
    expect(f.mock.calls[0]![0]).toBe("/api/v1/recipes")
  })
})
