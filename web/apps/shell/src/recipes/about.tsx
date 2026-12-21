import { Bot } from "lucide-react"

/** How to use a recipe. Shown on the gallery and, compact, on each recipe page. */
export function HowToUse({ compact = false }: { compact?: boolean }) {
  return (
    <ol className={compact ? "list-decimal space-y-1.5 pl-5 text-sm" : "list-decimal space-y-2 pl-5"}>
      <li>
        <a href="https://cutwire.org/drift" className="text-primary underline underline-offset-2">
          Install Drift
        </a>
        .
      </li>
      <li>
        In Drift, turn on <strong>Settings -&gt; Agent access</strong>, or add the stdio bridge (<code className="text-sm">drift --mcp-stdio</code>) to your agent's MCP
        servers.
      </li>
      <li>Download a recipe and unzip it.</li>
      <li>Give the folder to an MCP-capable agent, such as Claude Code, and ask it for the video with your own inputs.</li>
    </ol>
  )
}

/** The short statement every recipe page carries: what these are and are not. */
export function AgentNote() {
  return (
    <p className="flex gap-2 text-sm text-muted-foreground">
      <Bot className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden />
      <span>
        An example of agentic editing: an AI agent built this demo in Drift through its MCP server. It is not a project for manual editing. The brands and copy in the
        demo are invented.
      </span>
    </p>
  )
}
