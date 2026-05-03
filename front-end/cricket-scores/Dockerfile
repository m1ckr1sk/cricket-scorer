FROM node:24-alpine AS build
WORKDIR /app

ARG REACT_APP_API_BASE_URL=/api
ENV REACT_APP_API_BASE_URL=$REACT_APP_API_BASE_URL

COPY front-end/cricket-scores/package.json front-end/cricket-scores/package-lock.json ./
RUN npm ci

COPY front-end/cricket-scores/ ./
RUN npm run build

FROM nginx:1.27-alpine
EXPOSE 80

ARG API_PROXY_UPSTREAM=http://localhost:4000
ENV API_PROXY_UPSTREAM=$API_PROXY_UPSTREAM

COPY front-end/cricket-scores/nginx.conf /etc/nginx/templates/default.conf.template
COPY --from=build /app/build /usr/share/nginx/html
