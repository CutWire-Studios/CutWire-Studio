const features: Record<string, string> = {
  lottie: "Lottie animation",
  procedural3d: "Procedural 3D",
  model3d: "3D models",
  "color-grading": "Colour grading",
  keyframes: "Keyframes",
  text: "Text and titles",
  transitions: "Transitions",
  audio: "Audio",
  voiceover: "Voiceover",
  captions: "Captions",
  particles: "Particles",
  "beat-sync": "Beat sync",
  shapes: "Shapes",
  masks: "Masks",
}

export const featureLabel = (id: string): string => features[id] ?? id

const inputTypes: Record<string, string> = {
  text: "Text",
  "text[]": "List of texts",
  number: "Number",
  integer: "Number",
  boolean: "Yes or no",
  choice: "Choice",
  color: "Colour",
  "color[]": "Colours",
  image: "Image",
  "image[]": "Images",
  svg: "SVG",
  model3d: "3D model",
  video: "Video",
  "video[]": "Videos",
  audio: "Audio file",
  "media[]": "Photos or videos",
  data: "Data",
}

export const inputTypeLabel = (type: string): string => inputTypes[type] ?? type

/** "8.5" -> "8.5 s", whole seconds without a decimal. */
export const seconds = (n: number): string => `${Number.isInteger(n) ? n : n.toFixed(1)} s`

export function lengthText(d: { min: number; max: number }): string {
  return d.min === d.max ? seconds(d.min) : `${Number.isInteger(d.min) ? d.min : d.min.toFixed(1)}-${seconds(d.max)}`
}
