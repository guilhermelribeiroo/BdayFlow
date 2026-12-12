FROM node:24-alpine AS build
WORKDIR /app
COPY package*.json ./
RUN npm ci
COPY . .
RUN npm run build -- --configuration production

FROM nginx:1.31-alpine
RUN apk update && apk upgrade --available && rm -rf /var/cache/apk/*
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist/bdayflow-frontend/browser /usr/share/nginx/html
EXPOSE 80
