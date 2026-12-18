# The image that rac test runs this workspace in. rac.toolchain.json names this file.
FROM docker.io/library/python:3.15-slim@sha256:b70a7fb3e60ceaf202ec9643be7d05cfddd334840ec58c54cda64242d743e41d
COPY --from=ghcr.io/astral-sh/uv:0.13@sha256:492bbd8e3e2c99944a4c1d7b27710e89394d969552b744997797029223094c09 /uv /uvx /usr/local/bin/
