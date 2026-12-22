FROM node:22-alpine AS build
ARG MOMAP_UI=frontend
WORKDIR /workspace/apps
COPY apps/frontend/ ./frontend/
COPY apps/admin/ ./admin/
RUN case "$MOMAP_UI" in frontend|admin) ;; *) exit 1 ;; esac && \
    cd "$MOMAP_UI" && npm ci && npm run build && cp -a dist/browser /tmp/ui-dist

FROM nginx:1.27-alpine
ARG MOMAP_UI=frontend
COPY docker/nginx/${MOMAP_UI}.conf /etc/nginx/conf.d/default.conf
COPY --from=build /tmp/ui-dist/ /usr/share/nginx/html/
EXPOSE 8443 8444
