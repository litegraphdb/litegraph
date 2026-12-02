import json
from unittest.mock import Mock

import pytest

from litegraph_sdk.base import BaseClient
from litegraph_sdk.enums.enumeration_order_enum import EnumerationOrder_Enum
from litegraph_sdk.exceptions import BadRequestError, ResourceNotFoundError
from litegraph_sdk.models.edge import EdgeModel
from litegraph_sdk.models.enumeration_request import EnumerationRequestModel
from litegraph_sdk.models.enumeration_result import EnumerationResultModel
from litegraph_sdk.models.graphs import GraphModel
from litegraph_sdk.models.node import NodeModel
from litegraph_sdk.resources.edges import Edge
from litegraph_sdk.resources.graphs import Graph
from litegraph_sdk.resources.nodes import Node

TENANT = "00000000-0000-0000-0000-000000000000"
GRAPH = "01010101-0101-0101-0101-010101010101"
OBJECT_GUID = "11111111-1111-1111-1111-111111111111"
TOKEN = "22222222-2222-2222-2222-222222222222"


@pytest.fixture
def mock_client(monkeypatch):
    client = Mock(spec=BaseClient)
    client.tenant_guid = TENANT
    client.graph_guid = GRAPH
    monkeypatch.setattr("litegraph_sdk.configuration._client", client)
    return client


def _graph(**extra):
    return {
        "GUID": OBJECT_GUID,
        "TenantGUID": TENANT,
        "Name": "Graph",
        "CreatedUtc": "2026-01-01T00:00:00.000000Z",
        "LastUpdateUtc": "2026-01-01T00:00:00.000000Z",
        **extra,
    }


def _node(**extra):
    return {**_graph(**extra), "GraphGUID": GRAPH, "Name": "Node"}


def _edge(**extra):
    return {
        **_node(**extra),
        "Name": "Edge",
        "From": "33333333-3333-3333-3333-333333333333",
        "To": "44444444-4444-4444-4444-444444444444",
        "Cost": 1,
    }


RESOURCES = [
    pytest.param(Graph, GraphModel, _graph, f"v1.0/tenants/{TENANT}/graphs", f"v2.0/tenants/{TENANT}/graphs", id="graphs"),
    pytest.param(
        Node,
        NodeModel,
        _node,
        f"v1.0/tenants/{TENANT}/graphs/{GRAPH}/nodes",
        f"v2.0/tenants/{TENANT}/graphs/{GRAPH}/nodes",
        id="nodes",
    ),
    pytest.param(
        Edge,
        EdgeModel,
        _edge,
        f"v1.0/tenants/{TENANT}/graphs/{GRAPH}/edges",
        f"v2.0/tenants/{TENANT}/graphs/{GRAPH}/edges",
        id="edges",
    ),
]


@pytest.mark.parametrize("resource, model, factory, v1_base, v2_base", RESOURCES)
def test_read_first_posts_data_query_and_relevance(mock_client, resource, model, factory, v1_base, v2_base):
    mock_client.request.return_value = factory(TextScore=2.25)

    result = resource.read_first(
        graph_id=GRAPH,
        Ordering="Relevance",
        DataQuery='"new york" eng*',
        Labels=["label1"],
        IncludeData=True,
    )

    args, kwargs = mock_client.request.call_args
    assert args[0] == "POST"
    assert args[1] == f"{v1_base}/first"
    assert kwargs["headers"] == {"Content-Type": "application/json"}
    body = json.loads(kwargs["data"])
    assert body == {
        "Ordering": "Relevance",
        "DataQuery": '"new york" eng*',
        "Labels": ["label1"],
        "IncludeData": True,
    }
    assert isinstance(result, model)
    assert result.guid == OBJECT_GUID
    assert result.text_score == 2.25


@pytest.mark.parametrize("resource, model, factory, v1_base, v2_base", RESOURCES)
def test_read_first_returns_none_when_nothing_matches(mock_client, resource, model, factory, v1_base, v2_base):
    mock_client.request.side_effect = ResourceNotFoundError("No matching records found.")

    assert resource.read_first(graph_id=GRAPH, DataQuery="nothing matches") is None


@pytest.mark.parametrize("resource, model, factory, v1_base, v2_base", RESOURCES)
def test_read_first_raises_other_errors(mock_client, resource, model, factory, v1_base, v2_base):
    mock_client.request.side_effect = BadRequestError("Invalid DataQuery.")

    with pytest.raises(BadRequestError):
        resource.read_first(graph_id=GRAPH, DataQuery="a*")


def test_read_first_uses_client_graph_guid_by_default(mock_client):
    mock_client.request.return_value = _node()

    Node.read_first(Name="Node")

    assert mock_client.request.call_args[0][1] == f"v1.0/tenants/{TENANT}/graphs/{GRAPH}/nodes/first"


def test_read_first_requires_tenant_and_graph(mock_client):
    mock_client.graph_guid = None
    with pytest.raises(ValueError, match="Graph GUID is required"):
        Edge.read_first(Name="Edge")

    mock_client.tenant_guid = None
    with pytest.raises(ValueError, match="Tenant GUID is required"):
        Graph.read_first(Name="Graph")


@pytest.mark.parametrize("resource, model, factory, v1_base, v2_base", RESOURCES)
def test_enumerate_posts_enumeration_request(mock_client, resource, model, factory, v1_base, v2_base):
    mock_client.request.return_value = {
        "Success": True,
        "MaxResults": 1,
        "ContinuationToken": TOKEN,
        "EndOfResults": False,
        "TotalRecords": 3,
        "RecordsRemaining": 2,
        "Objects": [factory(TextScore=1.75)],
    }

    result = resource.enumerate(
        graph_id=GRAPH,
        ordering=EnumerationOrder_Enum.Relevance,
        data_query="alpha OR beta",
        max_results=1,
        skip=0,
        continuation_token=OBJECT_GUID,
        include_data=True,
        include_subordinates=True,
        labels=["label1"],
        tags={"key": "value"},
        expr={"Left": "Hello", "Operator": "Equals", "Right": "World"},
    )

    args, kwargs = mock_client.request.call_args
    assert args[0] == "POST"
    assert args[1] == v2_base
    assert kwargs["json"] == {
        "Ordering": "Relevance",
        "DataQuery": "alpha OR beta",
        "MaxResults": 1,
        "Skip": 0,
        "ContinuationToken": OBJECT_GUID,
        "IncludeData": True,
        "IncludeSubordinates": True,
        "Labels": ["label1"],
        "Tags": {"key": "value"},
        "Expr": {"Left": "Hello", "Operator": "Equals", "Right": "World"},
    }
    assert isinstance(result, EnumerationResultModel)
    assert result.total_records == 3
    assert result.records_remaining == 2
    assert result.end_of_results is False
    assert result.continuation_token == TOKEN
    assert len(result.objects) == 1
    assert isinstance(result.objects[0], model)
    assert result.objects[0].text_score == 1.75


@pytest.mark.parametrize("resource, model, factory, v1_base, v2_base", RESOURCES)
def test_enumerate_sends_empty_body_by_default(mock_client, resource, model, factory, v1_base, v2_base):
    mock_client.request.return_value = {"Objects": [factory()], "TotalRecords": 1}

    result = resource.enumerate(graph_id=GRAPH)

    assert mock_client.request.call_args[1]["json"] == {}
    assert result.objects[0].guid == OBJECT_GUID
    assert result.objects[0].text_score is None


def test_enumerate_accepts_request_model_and_dict(mock_client):
    mock_client.request.return_value = {"Objects": []}

    Node.enumerate(request=EnumerationRequestModel(DataQuery="eng*", Ordering="Relevance", MaxResults=10))
    assert mock_client.request.call_args[1]["json"] == {
        "DataQuery": "eng*",
        "Ordering": "Relevance",
        "MaxResults": 10,
    }
    assert mock_client.request.call_args[0][1] == f"v2.0/tenants/{TENANT}/graphs/{GRAPH}/nodes"

    Graph.enumerate(request={"DataQuery": "eng*", "ContinuationToken": TOKEN})
    assert mock_client.request.call_args[1]["json"] == {"DataQuery": "eng*", "ContinuationToken": TOKEN}
    assert mock_client.request.call_args[0][1] == f"v2.0/tenants/{TENANT}/graphs"


def test_enumerate_rejects_invalid_arguments(mock_client):
    with pytest.raises(TypeError):
        Node.enumerate(request={"DataQuery": "eng*"}, max_results=10)
    with pytest.raises(TypeError):
        Node.enumerate(request="DataQuery=eng*")
    with pytest.raises(ValueError):
        Node.enumerate(max_results=0)
    with pytest.raises(ValueError):
        Node.enumerate(max_results=1001)
    with pytest.raises(ValueError):
        Node.enumerate(skip=-1)
    mock_client.request.assert_not_called()

    mock_client.graph_guid = None
    with pytest.raises(ValueError, match="Graph GUID is required"):
        Edge.enumerate()


def test_enumeration_request_model_serializes_with_aliases():
    request = EnumerationRequestModel(data_query='"new york"', ordering=EnumerationOrder_Enum.Relevance)
    data = request.model_dump(mode="json", by_alias=True, exclude_none=True)
    assert data == {"DataQuery": '"new york"', "Ordering": "Relevance"}
    restored = EnumerationRequestModel.model_validate(data)
    assert restored.data_query == '"new york"'
    assert restored.ordering == EnumerationOrder_Enum.Relevance


def test_enumeration_request_model_accepts_expr_model_or_dict():
    from litegraph_sdk.models.expression import ExprModel

    typed = EnumerationRequestModel(expr=ExprModel(Left="Name", Operator="Equal", Right="Ada"))
    assert typed.model_dump(mode="json", by_alias=True, exclude_none=True) == {
        "Expr": {"Left": "Name", "Operator": "Equal", "Right": "Ada"}
    }
    untyped = EnumerationRequestModel(Expr={"Left": "Age", "Operator": "GreaterThanOrEqualTo", "Right": 21})
    assert untyped.model_dump(mode="json", by_alias=True, exclude_none=True) == {
        "Expr": {"Left": "Age", "Operator": "GreaterThanOrEqualTo", "Right": 21}
    }
