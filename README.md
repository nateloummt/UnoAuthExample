# KitchenScratch

## How to generate OpenAPI client

```
dotnet tool install --global Microsoft.OpenApi.Kiota
kiota generate --openapi KitchenScratch.Blazor/KitchenScratch.Blazor.json --language CSharp --class-name KitchenScratchClient --namespace-name KitchenScratch.Client --output ./KitchenScratch/Client
```
