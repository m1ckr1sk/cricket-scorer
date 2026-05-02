FROM node:20-alpine AS build
WORKDIR /app

ARG REACT_APP_API_BASE_URL=http://localhost:4000
ENV REACT_APP_API_BASE_URL=$REACT_APP_API_BASE_URL

COPY front-end/cricket-scores/package.json front-end/cricket-scores/package-lock.json ./
RUN npm ci

COPY front-end/cricket-scores/ ./
RUN npm run build

FROM nginx:1.27-alpine
EXPOSE 80

COPY front-end/cricket-scores/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/build /usr/share/nginx/html
