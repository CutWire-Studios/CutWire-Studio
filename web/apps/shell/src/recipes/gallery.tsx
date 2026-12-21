import { recipes, type Recipe } from "@cutwire/api-client"
import { Badge, Button, EmptyState, Skeleton } from "@cutwire/ui"
import { AlertTriangle, Bot, ExternalLink } from "lucide-react"
import { Link } from "react-router-dom"
import { useAsync } from "../community/data"
import { HowToUse } from "./about"

function RecipeCard({ recipe }: { recipe: Recipe }) {
  const demo = recipe.demos.find((d) => d.aspect === "16:9") ?? recipe.demos[0]
  return (
    <li>
      <Link to={`/recipes/${recipe.id}`} className="panel panel-hover group flex h-full flex-col overflow-hidden">
        <div className="flex aspect-video items-center justify-center overflow-hidden bg-muted">
          {demo && (
            <img
              src={demo.posterUrl}
              alt=""
              width={demo.posterWidth}
              height={demo.posterHeight}
              loading="lazy"
              decoding="async"
              className="h-full w-full object-contain transition-transform group-hover:scale-[1.02]"
            />
          )}
        </div>
        <div className="flex flex-1 flex-col gap-2 p-4">
          <h2 className="text-label-md !text-base">{recipe.title}</h2>
          <p className="line-clamp-3 text-sm text-muted-foreground">{recipe.summary}</p>
          <div className="mt-auto flex flex-wrap gap-1.5 pt-2" aria-label="Aspect ratios">
            {recipe.demos.map((d) => (
              <Badge key={d.aspect}>{d.aspect}</Badge>
            ))}
          </div>
        </div>
      </Link>
    </li>
  )
}

export function RecipeGallery() {
  const { data, loading, error, reload } = useAsync(() => recipes.list(), [])

  return (
    <div className="space-y-10">
      <header className="max-w-3xl space-y-4">
        <p className="text-eyebrow text-primary">Drift AI Recipes</p>
        <h1 className="text-headline-lg">Agentic video editing in Drift</h1>
        <p className="text-body-lg text-muted-foreground">
          Each recipe is an example of an AI agent making a finished video in Drift through Drift's MCP server. The agent reads the recipe, asks for your inputs, builds the
          project with MCP calls, checks the frames and exports the video. These are examples and starting points for agents, not projects to open and edit by hand.
        </p>
        <p className="text-sm text-muted-foreground">
          Every demo here was built by an AI agent driving Drift, without manual edits. The brands and copy in the demos are invented.
        </p>
        {data?.repo && (
          <p className="text-sm">
            <a href={data.repo} target="_blank" rel="noopener noreferrer" className="inline-flex items-center gap-1 text-primary underline underline-offset-2">
              All recipes and the shared Drift skill on GitHub <ExternalLink className="size-3.5" aria-hidden />
            </a>
          </p>
        )}
      </header>

      <section className="panel max-w-3xl space-y-3 p-6" aria-labelledby="recipes-how">
        <h2 id="recipes-how" className="text-label-md">
          How to use a recipe
        </h2>
        <HowToUse />
      </section>

      {error ? (
        <EmptyState
          icon={<AlertTriangle className="size-6" aria-hidden />}
          title="Could not load the recipes"
          description={error.message}
          action={<Button onClick={reload}>Try again</Button>}
        />
      ) : loading || !data ? (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3" aria-busy="true" aria-label="Loading recipes">
          {Array.from({ length: 6 }, (_, i) => (
            <li key={i}>
              <Skeleton className="aspect-[4/3] w-full rounded-2xl" />
            </li>
          ))}
        </ul>
      ) : !data.available ? (
        <EmptyState
          icon={<Bot className="size-6" aria-hidden />}
          title="AI Recipes are coming soon"
          description="The recipes and their demo videos are not published on this server yet."
        />
      ) : (
        <ul className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {data.recipes.map((r) => (
            <RecipeCard key={r.id} recipe={r} />
          ))}
        </ul>
      )}
    </div>
  )
}
