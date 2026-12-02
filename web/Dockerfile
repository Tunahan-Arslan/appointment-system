# Web image: builds the React app, then nginx serves it and forwards /api to the API container (D-49).
# Build context is the web/ folder:  docker build web

# Debian based (glibc) like the CI runner, so the native build tools (TypeScript 7, rolldown, oxlint) match.
FROM node:26-slim AS build
WORKDIR /app
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npm run build

FROM nginx:stable-alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
