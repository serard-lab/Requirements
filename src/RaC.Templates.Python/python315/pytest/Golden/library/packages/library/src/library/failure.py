class Failure(Exception):
    # The state goes here.

    def __init__(self, message: str) -> None:
        raise NotImplementedError
