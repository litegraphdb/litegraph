import json
from datetime import datetime, timezone
from unittest.mock import Mock, patch

import pytest
from litegraph_sdk.configuration import configure
from litegraph_sdk.exceptions import BadRequestError
from litegraph_sdk.models.edge import EdgeModel
from litegraph_sdk.resources.edges import Edge


# Fixtures
@pytest.fixture(autouse=True)
def mock_http_client():
    """Mock the HTTP client to prevent actual network calls"""
    with patch("httpx.Client") as mock:
        client_instance = Mock()
        mock.return_value = client_instance
        yield client_instance


@pytest.fixture(autouse=True)
def setup_sdk():
    """Configure the SDK with a mock client for each test"""
    configure(
        endpoint="https://test.com",
        tenant_guid="test-tenant-guid",
        graph_guid="test-graph-guid",
    )
    yield


@pytest.fixture
def sample_edges_response():
    """Sample response for edges among nodes (a plain JSON array)"""
    return [
        {
            "GUID": "edge-1",
            "GraphGUID": "test-graph-guid",
            "Name": "Edge 1",
            "From": "node-1",
            "To": "node-2",
            "Cost": 5,
            "CreatedUtc": datetime.now(timezone.utc).isoformat(),
            "Data": {"key": "value1"},
        },
        {
            "GUID": "edge-2",
            "GraphGUID": "test-graph-guid",
            "Name": "Edge 2",
            "From": "node-2",
            "To": "node-3",
            "Cost": 3,
            "CreatedUtc": datetime.now(timezone.utc).isoformat(),
            "Data": {"key": "value2"},
        },
    ]


def _ok(mock_http_client, payload):
    mock_response = Mock()
    mock_response.status_code = 200
    mock_response.json.return_value = payload
    mock_http_client.request.return_value = mock_response


def test_read_among_nodes_successful(mock_http_client, sample_edges_response):
    """Test successful retrieval of edges among a set of nodes"""
    _ok(mock_http_client, sample_edges_response)

    result = Edge.read_among_nodes(
        "test-graph-guid", ["node-1", "node-2", "node-3"], max_results=500
    )

    assert len(result) == 2
    assert all(isinstance(edge, EdgeModel) for edge in result)
    assert result[0].guid == "edge-1"
    assert result[1].to_node_guid == "node-3"

    mock_http_client.request.assert_called_once()
    called_args = mock_http_client.request.call_args
    assert called_args[0][0] == "POST"
    assert called_args[0][1].endswith(
        "v1.0/tenants/test-tenant-guid/graphs/test-graph-guid/edges/among"
    )
    body = json.loads(called_args[1]["data"])
    assert body == {"NodeGUIDs": ["node-1", "node-2", "node-3"], "MaxResults": 500}
    assert called_args[1]["headers"]["Content-Type"] == "application/json"


def test_read_among_nodes_default_max_results(mock_http_client):
    """Test that max_results defaults to 10000 and graph GUID falls back to the client"""
    _ok(mock_http_client, [])

    result = Edge.read_among_nodes(None, ["node-1"])

    assert result == []
    called_args = mock_http_client.request.call_args
    assert "graphs/test-graph-guid/edges/among" in called_args[0][1]
    assert json.loads(called_args[1]["data"]) == {
        "NodeGUIDs": ["node-1"],
        "MaxResults": 10000,
    }


def test_read_among_nodes_bad_request(mock_http_client):
    """Test that a 400 from the server surfaces as BadRequestError"""
    mock_http_client.request.side_effect = BadRequestError("Invalid node GUIDs")

    with pytest.raises(BadRequestError):
        Edge.read_among_nodes("test-graph-guid", ["node-1"])


@pytest.mark.parametrize(
    "node_guids, max_results, error",
    [
        (None, 10000, TypeError),
        ([], 10000, ValueError),
        ([f"node-{i}" for i in range(1001)], 10000, ValueError),
        (["node-1", "NODE-1"], 10000, ValueError),
        (["node-1", ""], 10000, ValueError),
        (["node-1"], 0, ValueError),
        (["node-1"], 100001, ValueError),
        (["node-1"], 1.5, ValueError),
        (["node-1"], True, ValueError),
    ],
)
def test_read_among_nodes_validation(mock_http_client, node_guids, max_results, error):
    """Test argument validation happens before any request is sent"""
    with pytest.raises(error):
        Edge.read_among_nodes("test-graph-guid", node_guids, max_results=max_results)
    mock_http_client.request.assert_not_called()


def test_read_among_nodes_limits_accepted(mock_http_client):
    """Test the boundary values are accepted"""
    _ok(mock_http_client, [])
    guids = [f"node-{i}" for i in range(1000)]
    Edge.read_among_nodes("test-graph-guid", guids, max_results=100000)
    Edge.read_among_nodes("test-graph-guid", ["node-1"], max_results=1)
    assert mock_http_client.request.call_count == 2
