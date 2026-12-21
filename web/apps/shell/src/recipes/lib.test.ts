import { describe, expect, it } from "vitest"
import { featureLabel, inputTypeLabel, lengthText, seconds } from "./lib"

describe("recipe labels", () => {
  it("names known features and input types and passes unknown ones through", () => {
    expect(featureLabel("beat-sync")).toBe("Beat sync")
    expect(featureLabel("hologram")).toBe("hologram")
    expect(inputTypeLabel("image[]")).toBe("Images")
    expect(inputTypeLabel("mystery")).toBe("mystery")
  })

  it("formats lengths in seconds", () => {
    expect(seconds(9)).toBe("9 s")
    expect(seconds(9.392)).toBe("9.4 s")
    expect(lengthText({ min: 8, max: 11 })).toBe("8-11 s")
    expect(lengthText({ min: 2.5, max: 2.5 })).toBe("2.5 s")
  })
})
