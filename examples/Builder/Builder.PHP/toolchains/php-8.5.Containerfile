# The image that rac test runs this workspace in. rac.toolchain.json names this file.
FROM docker.io/library/php:8.5-cli@sha256:e33c9c494e41d56e18c4e9609b98dbdeac68682916cd7d2917582492a6e15618
COPY --from=docker.io/library/composer:2@sha256:25dd5de7533c436451493efa4f12e49773629edd1e695d3f5d57d01933ff4ce4 /usr/bin/composer /usr/bin/composer
# Composer unpacks packages with unzip.
RUN apt-get update && apt-get install -y --no-install-recommends unzip && rm -rf /var/lib/apt/lists/*
