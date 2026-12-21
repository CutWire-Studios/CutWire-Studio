import { recipes, type Recipe, type RecipeDemo } from "@cutwire/api-client"
import { Badge, Button, EmptyState, Skeleton } from "@cutwire/ui"
import { AlertTriangle, ArrowLeft, Download, ExternalLink, SearchX } from "lucide-react"
import { useState, type ReactNode } from "react"
import { Link, useParams } from "react-router-dom"
import { useAsync } from "../community/data"
import { formatBytes } from "../community/lib/text"
import { AgentNote, HowToUse } from "./about"
import { featureLabel, inputTypeLabel, lengthText, seconds } from "./lib"

function Player({ demos, title }: { demos: RecipeDemo[]; title: string }) {
  const [aspect, setAspect] = useState(demos[0]?.aspect)
  const demo = demos.find((d) => d.aspect === aspect) ?? demos[0]
  if (!demo) return null
  const ratio = demo.width / demo.height
  return (
    <div className="space-y-3">
      {demos.length > 1 && (
        <div className="flex flex-wrap gap-2" role="group" aria-label="Aspect ratio">
          {demos.map((d) => (
            <Button key={d.aspect} size="sm" variant={d.aspect === demo.aspect ? "primary" : "secondary"} aria-pressed={d.aspect === demo.aspect} onClick={() => setAspect(d.aspect)}>
              {d.aspect}
            </Button>
          ))}
        </div>
      )}
      {/* The width cap keeps tall formats inside the viewport; the poster holds the box until playback. */}
      <div className="mx-auto overflow-hidden rounded-xl bg-black" style={{ aspectRatio: `${demo.width} / ${demo.height}`, maxWidth: `min(100%, calc(75dvh * ${ratio}))` }}>
        <video
          key={demo.videoUrl}
          src={demo.videoUrl}
          poster={demo.posterUrl}
          controls
          playsInline
          preload="none"
          className="h-full w-full"
          aria-label={`${title} demo, ${demo.aspect}`}
        />
      </div>
      <p className="text-center text-xs text-muted-foreground">
        {demo.aspect} demo, {demo.width}x{demo.height}, {seconds(demo.durationSec)}, {formatBytes(demo.videoBytes)}
      </p>
    </div>
  )
}

function Section({ title, children }: { title: string; children: ReactNode }) {
  return (
    <section className="space-y-3" aria-label={title}>
      <h2 className="text-label-md">{title}</h2>
      {children}
    </section>
  )
}

function Addons({ ids }: { ids: string[] }) {
  return ids.length === 0 ? <span className="text-muted-foreground">none</span> : <>{ids.map((a) => <code key={a} className="mr-2 text-sm">{a}</code>)}</>
}

function Details({ recipe }: { recipe: Recipe }) {
  const r = recipe.requires
  return (
    <div className="grid gap-8 lg:grid-cols-2">
      <Section title="What the agent asks you for">
        <ul className="divide-y divide-border rounded-xl border border-border">
          {recipe.inputs.map((i) => (
            <li key={i.key} className="flex items-start justify-between gap-3 px-4 py-2.5 text-sm">
              <span className="min-w-0 break-words">{i.label}</span>
              <span className="flex shrink-0 items-center gap-1.5 text-muted-foreground">
                {inputTypeLabel(i.type)}
                {i.required ? <Badge tone="primary">Required</Badge> : <Badge>Optional</Badge>}
              </span>
            </li>
          ))}
        </ul>
      </Section>

      <div className="space-y-8">
        <Section title="What the agent needs">
          <dl className="grid grid-cols-[auto_1fr] gap-x-4 gap-y-2 text-sm">
            <dt className="text-muted-foreground">Drift</dt>
            <dd>{recipe.minDrift} or later, with Agent access on</dd>
            <dt className="text-muted-foreground">Required addons</dt>
            <dd>
              <Addons ids={r.addons} />
            </dd>
            <dt className="text-muted-foreground">Optional addons</dt>
            <dd>
              <Addons ids={r.optionalAddons} />
            </dd>
            {r.procedurals.length > 0 && (
              <>
                <dt className="text-muted-foreground">Procedural 3D</dt>
                <dd>
                  <Addons ids={r.procedurals} /> <span className="text-muted-foreground">(included in the download)</span>
                </dd>
              </>
            )}
            <dt className="text-muted-foreground">Length</dt>
            <dd>{lengthText(recipe.duration)}</dd>
          </dl>
          <p className="text-sm text-muted-foreground">The agent asks before it installs an addon{r.billable ? ", makes a billable call" : ""} or downloads media.</p>
        </Section>

        <Section title="What it uses">
          <div className="flex flex-wrap gap-1.5">
            {recipe.features.map((f) => (
              <Badge key={f}>{featureLabel(f)}</Badge>
            ))}
          </div>
        </Section>
      </div>

      {recipe.limitations.length > 0 && (
        <Section title="Limitations">
          <ul className="list-disc space-y-1.5 pl-5 text-sm">
            {recipe.limitations.map((l) => (
              <li key={l}>{l}</li>
            ))}
          </ul>
        </Section>
      )}

      {recipe.credits.length > 0 && (
        <Section title="Credits">
          <ul className="space-y-1.5 text-sm">
            {recipe.credits.map((c) => (
              <li key={c.file}>
                {c.source ? (
                  <a href={c.source} target="_blank" rel="noopener noreferrer" className="inline-flex items-center gap-1 text-primary underline underline-offset-2">
                    {c.title} <ExternalLink className="size-3.5" aria-hidden />
                  </a>
                ) : (
                  c.title
                )}{" "}
                by {c.author} ({c.license})
              </li>
            ))}
          </ul>
        </Section>
      )}
    </div>
  )
}

export function RecipePage() {
  const { id = "" } = useParams()
  const { data, loading, error, reload } = useAsync(() => recipes.list(), [])
  const back = (
    <Button asChild variant="ghost" size="sm">
      <Link to="/recipes">
        <ArrowLeft className="size-4" aria-hidden /> All recipes
      </Link>
    </Button>
  )

  if (error) {
    return (
      <EmptyState
        icon={<AlertTriangle className="size-6" aria-hidden />}
        title="Could not load this recipe"
        description={error.message}
        action={<Button onClick={reload}>Try again</Button>}
      />
    )
  }
  if (loading || !data) return <Skeleton className="aspect-video w-full max-w-4xl rounded-xl" />
  const recipe = data.recipes.find((r) => r.id === id)
  if (!recipe) return <EmptyState icon={<SearchX className="size-6" aria-hidden />} title="Recipe not found" action={back} />

  return (
    <div className="space-y-10">
      <div className="space-y-6">
        {back}
        <div className="grid gap-8 lg:grid-cols-[1fr_22rem]">
          <div className="min-w-0">
            <Player demos={recipe.demos} title={recipe.title} />
          </div>
          <div className="space-y-5">
            <div className="space-y-2">
              <h1 className="text-headline-md break-words">{recipe.title}</h1>
              <p className="text-muted-foreground">{recipe.summary}</p>
            </div>
            <AgentNote />
            <div className="space-y-2">
              <Button asChild className="w-full">
                <a href={recipe.download.url} download={recipe.download.fileName}>
                  <Download className="size-4" aria-hidden /> Download recipe ({formatBytes(recipe.download.bytes)})
                </a>
              </Button>
              <p className="text-xs break-words text-muted-foreground">
                {recipe.download.fileName}. CC0 1.0, except files listed in its CREDITS.md.
              </p>
            </div>
            <section className="panel space-y-3 p-4" aria-label="How to use it">
              <h2 className="text-label-md">How to use it</h2>
              <HowToUse compact />
            </section>
            {recipe.producedWith && (
              <p className="text-xs text-muted-foreground">
                Recipe {recipe.version}. Demo built with Drift {recipe.producedWith.drift}
                {recipe.producedWith.date && ` on ${recipe.producedWith.date}`}.
              </p>
            )}
          </div>
        </div>
      </div>

      {recipe.description && <p className="max-w-3xl text-pretty">{recipe.description}</p>}
      <Details recipe={recipe} />
    </div>
  )
}
