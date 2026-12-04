FROM node:22-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm install --global npm@11.6.0 && npm ci
COPY . .
RUN npm run build

FROM nginx:alpine
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY proxy-common.conf /etc/nginx/snippets/voltech-proxy.conf
COPY --from=build /app/dist/frontend/browser/ /usr/share/nginx/html/
EXPOSE 80 443
