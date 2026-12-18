# The image that rac test runs this workspace in. rac.toolchain.json names this file.
FROM docker.io/library/php:8.4-cli@sha256:150f2510d8d74a01a9dffa2fcaf1ec59050b9b8d6cf5c29ffa32b668f4fa0f01
COPY --from=docker.io/library/composer:2@sha256:25dd5de7533c436451493efa4f12e49773629edd1e695d3f5d57d01933ff4ce4 /usr/bin/composer /usr/bin/composer
# Composer unpacks packages with unzip.
RUN apt-get update && apt-get install -y --no-install-recommends unzip && rm -rf /var/lib/apt/lists/*
