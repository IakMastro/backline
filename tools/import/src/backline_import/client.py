"""HTTP adapter for the Backline API."""

from enum import Enum

import httpx

from backline_import.models import ConcertPayload


class Outcome(Enum):
    CREATED = "created"
    ALREADY = "already imported"
    FAILED = "failed"


class AuthError(Exception):
    """The API rejected the token: stop the whole run."""


class BacklineClient:
    def __init__(
        self,
        base_url: str,
        token: str,
        *,
        transport: httpx.BaseTransport | None = None,
        retries: int = 3,
        backoff: float = 0.5,
    ) -> None:
        raise NotImplementedError

    def post_concert(self, payload: ConcertPayload) -> tuple[Outcome, str]:
        """POST /v1/concerts. 201 → CREATED; 409 → ALREADY; 400 → FAILED with the
        ProblemDetails errors; 401/403 → raise AuthError; 5xx or network error → retry,
        then FAILED."""
        raise NotImplementedError
