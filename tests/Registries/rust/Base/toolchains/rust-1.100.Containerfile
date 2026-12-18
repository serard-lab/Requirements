# The image that rac test runs this workspace in. rac.toolchain.json names this file.
FROM docker.io/library/rust:1.100-slim@sha256:391b75c3f92c9be38199a8c5b93a4e05394f1b33e288aac99f327706f918a578
# cargo-nextest runs the tests and writes their JUnit report. It is built once, with the image.
RUN rustup component add clippy rustfmt \
    && cargo install cargo-nextest --version 0.9.154 --locked --root /usr/local
