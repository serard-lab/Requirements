//! A sample product that takes another one from the local registry.

/// Greets someone, loudly.
#[must_use]
pub fn welcome(name: &str) -> String {
    rac_sample_base::greet(name) + "!"
}
