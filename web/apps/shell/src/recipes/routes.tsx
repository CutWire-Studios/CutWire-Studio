import { Route } from "react-router-dom"
import { RecipeGallery } from "./gallery"
import { RecipePage } from "./recipe-page"

export const recipeRoutes = (
  <>
    <Route path="/recipes" element={<RecipeGallery />} />
    <Route path="/recipes/:id" element={<RecipePage />} />
  </>
)
