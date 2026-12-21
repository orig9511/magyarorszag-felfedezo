FROM node:22-alpine AS build
WORKDIR /workspace/apps/frontend
COPY apps/frontend/package.json apps/frontend/package-lock.json ./
RUN npm ci
COPY apps/frontend/ ./
COPY apps/admin/ /workspace/apps/admin/
ARG MOMAP_UI=frontend
RUN if [ "$MOMAP_UI" = "admin" ]; then \
      npm run build:admin && cp -a dist-admin/browser /tmp/ui-dist; \
    else \
      npm run build && cp -a dist/browser /tmp/ui-dist; \
    fi

FROM nginx:1.27-alpine
ARG MOMAP_UI=frontend
COPY docker/nginx/${MOMAP_UI}.conf /etc/nginx/conf.d/default.conf
COPY --from=build /tmp/ui-dist/ /usr/share/nginx/html/
EXPOSE 8443 8444
