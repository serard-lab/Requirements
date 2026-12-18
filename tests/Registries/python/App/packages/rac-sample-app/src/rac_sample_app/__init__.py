"""A sample product that takes another one from the local registry."""

from rac_sample_base import greet


def welcome(name: str) -> str:
    """Greets someone, loudly."""
    return f"{greet(name)}!"
