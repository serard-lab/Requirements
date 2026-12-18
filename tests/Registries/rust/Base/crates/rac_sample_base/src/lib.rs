//! A sample product that another one uses.

/// Greets someone by name.
#[must_use]
pub fn greet(name: &str) -> String {
    format!("Hello, {name}")
}
