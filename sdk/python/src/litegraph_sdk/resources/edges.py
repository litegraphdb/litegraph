import json
from typing import List, Optional

from ..configuration import get_client
from ..exceptions import GRAPH_REQUIRED_ERROR, TENANT_REQUIRED_ERROR
from ..mixins import (
    JSON_CONTENT_TYPE,
    AllRetrievableAPIResource,
    CreateableAPIResource,
    CreateableMultipleAPIResource,
    DeletableAPIResource,
    DeleteAllAPIResource,
    DeleteMultipleAPIResource,
    EnumerableAPIResource,
    ExistsAPIResource,
    ReadFirstAPIResource,
    RetrievableAPIResource,
    SearchableAPIResource,
    UpdatableAPIResource,
)
from ..models.edge import EdgeModel
from ..models.search_node_edge import SearchRequest, SearchResultEdge
from ..utils.url_helper import _get_url

MAX_AMONG_NODE_GUIDS = 1000
MAX_AMONG_RESULTS = 100000


class Edge(
    ExistsAPIResource,
    CreateableAPIResource,
    CreateableMultipleAPIResource,
    RetrievableAPIResource,
    AllRetrievableAPIResource,
    UpdatableAPIResource,
    DeletableAPIResource,
    SearchableAPIResource,
    DeleteMultipleAPIResource,
    DeleteAllAPIResource,
    ReadFirstAPIResource,
    EnumerableAPIResource,
):
    """
    Edge resource class.
    """

    RESOURCE_NAME: str = "edges"
    MODEL = EdgeModel
    SEARCH_MODELS = SearchRequest, SearchResultEdge

    @classmethod
    def read_among_nodes(
        cls,
        graph_guid: Optional[str],
        node_guids: List[str],
        max_results: int = 10000,
    ) -> List[EdgeModel]:
        """
        Read every edge in a graph whose From and To nodes are both in node_guids
        (``POST v1.0/tenants/{tenant_guid}/graphs/{graph_guid}/edges/among``).

        Args:
            graph_guid (str, optional): Graph GUID. Defaults to the client's graph GUID when None or empty.
            node_guids (List[str]): Node GUIDs, 1 to 1000 distinct values (compared case-insensitively).
            max_results (int, optional): Maximum number of edges to return, 1 to 100000. Defaults to 10000.

        Returns:
            List[EdgeModel]: The edges whose endpoints are both in node_guids (empty when none match).

        Raises:
            TypeError: If node_guids is None.
            ValueError: If the tenant or graph GUID is not available, node_guids is empty, has more than 1000
                entries, contains empty values or duplicates, or max_results is not an integer from 1 to 100000.
            SdkException: For an error response from the server (for example BadRequestError on HTTP 400).
        """
        if node_guids is None:
            raise TypeError("node_guids cannot be None")
        node_guids = list(node_guids)
        if len(node_guids) < 1 or len(node_guids) > MAX_AMONG_NODE_GUIDS:
            raise ValueError(
                f"node_guids must contain between 1 and {MAX_AMONG_NODE_GUIDS} entries"
            )
        if any(not guid or not isinstance(guid, str) for guid in node_guids):
            raise ValueError("node_guids must contain only non-empty GUID strings")
        if len({guid.lower() for guid in node_guids}) != len(node_guids):
            raise ValueError("node_guids must not contain duplicates")
        if (
            isinstance(max_results, bool)
            or not isinstance(max_results, int)
            or max_results < 1
            or max_results > MAX_AMONG_RESULTS
        ):
            raise ValueError(
                f"max_results must be an integer between 1 and {MAX_AMONG_RESULTS}"
            )

        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        graph_guid = graph_guid or client.graph_guid
        if not graph_guid:
            raise ValueError(GRAPH_REQUIRED_ERROR)

        url = _get_url(cls, client.tenant_guid, graph_guid, "among")
        body = {"NodeGUIDs": node_guids, "MaxResults": max_results}
        instances = client.request(
            "POST", url, data=json.dumps(body).encode(), headers=JSON_CONTENT_TYPE
        )
        return [cls.MODEL.model_validate(instance) for instance in instances or []]
