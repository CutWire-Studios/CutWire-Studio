import { api } from "./client"

export interface RecipeInput {
  key: string
  type: string
  label: string
  required: boolean
}
export interface RecipeDemo {
  /** "16:9", "9:16", "1:1" or "4:5". */
  aspect: string
  width: number
  height: number
  durationSec: number
  videoUrl: string
  videoBytes: number
  posterUrl: string
  posterWidth: number
  posterHeight: number
}
export interface RecipeCredit {
  file: string
  title: string
  author: string
  source: string | null
  license: string
}
export interface Recipe {
  id: string
  version: string
  title: string
  summary: string
  description: string
  tags: string[]
  features: string[]
  limitations: string[]
  minDrift: string
  duration: { min: number; max: number; default: number }
  inputs: RecipeInput[]
  requires: { addons: string[]; optionalAddons: string[]; procedurals: string[]; billable: boolean }
  demos: RecipeDemo[]
  producedWith: { drift: string; date: string } | null
  credits: RecipeCredit[]
  download: { url: string; fileName: string; bytes: number; sha256: string }
}
export interface RecipeLibrary {
  /** False until a recipe library is published on the server. */
  available: boolean
  /** Source repository of the recipes and the shared skill. */
  repo: string | null
  recipes: Recipe[]
}

export const recipes = {
  list: () => api<RecipeLibrary>("/recipes"),
}
