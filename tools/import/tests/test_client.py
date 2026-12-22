"""Part C: BacklineClient, one POST at a time (rule 3.3.14). The API is a MockTransport.

These are the client's own building blocks; the AC and F cases are in test_runner.py.
"""

import datetime
import json
from collections.abc import Callable

import httpx
import pytest

from backline_import.client import AuthError, BacklineClient, Outcome
from backline_import.models import ConcertPayload

PAYLOAD = ConcertPayload(
    row=2,
    title="Βραδιά Ροκ",
    date=datetime.date(2024, 6, 14),
    venue="Test Hall",
    city=None,
    promoter=None,
    rating=4,
    notes=None,
    artists=("Band A", "Band B"),
)


def make_client(handler: Callable[[httpx.Request], httpx.Response]) -> BacklineClient:
    return BacklineClient(
        "http://backline.test", "test-token", transport=httpx.MockTransport(handler)
    )


def test_R3314_sends_one_authorised_json_post() -> None:
    requests: list[httpx.Request] = []

    def handler(request: httpx.Request) -> httpx.Response:
        requests.append(request)
        return httpx.Response(201)

    outcome, _ = make_client(handler).post_concert(PAYLOAD)

    assert outcome is Outcome.CREATED
    [request] = requests
    assert request.method == "POST"
    assert str(request.url) == "http://backline.test/v1/concerts"
    assert request.headers["Authorization"] == "Bearer test-token"
    assert request.headers["Content-Type"] == "application/json"
    assert json.loads(request.content) == PAYLOAD.to_json()
    assert set(request.extensions["timeout"].values()) == {10}


def test_R3314_409_means_already_imported() -> None:
    outcome, _ = make_client(lambda _: httpx.Response(409)).post_concert(PAYLOAD)

    assert outcome is Outcome.ALREADY


def test_R3314_400_flattens_the_problem_details(sleeps) -> None:
    errors = {"Rating": ["Too high.", "Not an integer."], "Title": ["Required."]}
    client = make_client(lambda _: httpx.Response(400, json={"errors": errors}))

    assert client.post_concert(PAYLOAD) == (
        Outcome.FAILED,
        "400: Rating: Too high.; Rating: Not an integer.; Title: Required.",
    )
    assert sleeps == [], "a 400 will not get better: no retry"


@pytest.mark.parametrize("status", [401, 403])
def test_R3314_rejected_token_raises_auth_error(status, sleeps) -> None:
    client = make_client(lambda _: httpx.Response(status))

    with pytest.raises(AuthError) as raised:
        client.post_concert(PAYLOAD)

    assert str(raised.value) == (
        f"Token rejected ({status}): create one with `dotnet user-jwts create` "
        "and set BACKLINE_TOKEN."
    )
    assert sleeps == []


@pytest.mark.parametrize("error", [httpx.ConnectError, httpx.ReadTimeout])
def test_R3314_network_errors_are_retried_then_failed(error, sleeps) -> None:
    attempts = 0

    def handler(request: httpx.Request) -> httpx.Response:
        nonlocal attempts
        attempts += 1
        raise error("no answer", request=request)

    outcome, message = make_client(handler).post_concert(PAYLOAD)

    assert outcome is Outcome.FAILED
    assert message.endswith(" after 3 attempts")
    assert attempts == 3
    assert sleeps == [0.5, 1.0]


def test_R3314_a_retry_can_succeed(sleeps) -> None:
    answers = iter([httpx.Response(503), httpx.Response(201)])

    outcome, _ = make_client(lambda _: next(answers)).post_concert(PAYLOAD)

    assert outcome is Outcome.CREATED
    assert sleeps == [0.5]
