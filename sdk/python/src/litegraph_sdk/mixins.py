import json
import uuid
from typing import Any, Dict, List, Optional, Type, Union

from pydantic import BaseModel

from .configuration import get_client
from .enums.severity_enum import Severity_Enum
from .exceptions import (
    GRAPH_REQUIRED_ERROR,
    TENANT_REQUIRED_ERROR,
    ResourceNotFoundError,
    SdkException,
)
from .models.enumeration_request import EnumerationRequestModel
from .models.enumeration_result import EnumerationResultModel, parse_enumeration_result
from .sdk_logging import log_error
from .utils.url_helper import _get_url, _get_url_v2, _pagination_params

JSON_CONTENT_TYPE = {"Content-Type": "application/json"}


class ExistsAPIResource:
    """
    Mixin class for checking if a resource exists.
    If the resource exists, the method returns `True`, otherwise it returns `False`.
    """

    RESOURCE_NAME: str = ""
    REQUIRE_TENANT: bool = True

    @classmethod
    def exists(cls, resource_guid: str) -> bool:
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)

        graph_id = client.graph_guid
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id, resource_guid)
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, resource_guid)
        )

        try:
            client.request("HEAD", url)
            return True
        except Exception:
            return False


class CreateableAPIResource:
    """
    A mixin class for creating resources.
    This class implements a generic creation pattern for resources using Pydantic models
    for data validation and serialization.
    """

    MODEL: Optional[Type[BaseModel]] = None
    RESOURCE_NAME: str = ""
    REQUIRE_TENANT: bool = True
    CREATE_METHOD: str = "PUT"

    @classmethod
    def create(cls, **kwargs) -> "BaseModel":
        """
        Creates a new resource.

        Args:
            **kwargs: Keyword arguments for the request, including the resource data.
                - headers (dict, optional): Additional headers for the request.
                - _data (dict, optional): The data to be sent in the request body.

        Returns:
            BaseModel: The created resource, validated against the MODEL if defined.

        Raises:
            ValueError: If tenant GUID or graph GUID is required but not provided.
        """
        client = get_client()
        headers = kwargs.pop("headers", {})

        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)

        graph_id = client.graph_guid
        if cls.REQUIRE_GRAPH_GUID and not graph_id:
            raise ValueError(GRAPH_REQUIRED_ERROR)

        # Extract data from kwargs
        _data = kwargs.pop("_data", kwargs.copy())

        # Build URL based on requirements
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id)
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant)
        )
        if cls.MODEL is not None:
            data = cls.MODEL(**_data).model_dump(
                mode="json", by_alias=True, exclude_unset=True
            )

        # Make request and validate response
        instance = client.request(cls.CREATE_METHOD, url, json=data, headers=headers)
        return cls.MODEL.model_validate(instance) if cls.MODEL else instance


class CreateableMultipleAPIResource:
    """
    A mixin class for creating multiple resources at once.
    This class implements a generic creation pattern for multiple resources using Pydantic models
    for data validation and serialization.
    """

    MODEL: Optional[Type[BaseModel]] = None
    RESOURCE_NAME: str = ""
    REQUIRE_TENANT: bool = True

    @classmethod
    def create_multiple(cls, resource_guid: List[dict], return_mode: Optional[str] = None) -> List[BaseModel]:
        """
        Creates multiple resources in a single request.
        """
        if resource_guid is None:
            raise TypeError("Nodes parameter cannot be None")

        if not resource_guid:
            return []

        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        graph_id = client.graph_guid

        # Validate and serialize each node if MODEL is provided
        if cls.MODEL is not None:
            validated_nodes = [
                cls.MODEL(**node).model_dump(mode="json", by_alias=True)
                for node in resource_guid
            ]
        else:
            validated_nodes = resource_guid

        query_params = {}
        if return_mode is not None:
            normalized_return_mode = str(return_mode).lower()
            if normalized_return_mode not in ("full", "minimal"):
                raise ValueError("return_mode must be 'full' or 'minimal'")
            query_params["return"] = normalized_return_mode

        # Construct URL for multiple creation
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id, "bulk", **query_params)
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, "bulk", **query_params)
        )

        # Make the request
        instances = client.request("PUT", url, json=validated_nodes)

        # Validate response data if MODEL is provided
        if cls.MODEL is not None:
            return [cls.MODEL.model_validate(instance) for instance in instances]
        return instances


class RetrievableAPIResource:
    """
    A mixin class for retrieving resources.
    This class implements a generic retrieval pattern for resources using Pydantic models
    (for data validation and deserialization).
    """

    RESOURCE_NAME: str = ""
    REQUIRE_GRAPH_GUID: bool = True
    MODEL: Optional[Type[BaseModel]] = None
    REQUIRE_TENANT: bool = True

    @classmethod
    def retrieve(cls, resource_guid: str) -> "BaseModel":
        """
        Retrieve a specific instance of the resource by its ID.
        """
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        graph_id = client.graph_guid
        if cls.REQUIRE_GRAPH_GUID and not graph_id:
            raise ValueError(GRAPH_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id, resource_guid)
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, resource_guid)
        )
        instance = client.request("GET", url)

        return cls.MODEL.model_validate(instance) if cls.MODEL else instance


class UpdatableAPIResource:
    """
    A mixin class for updating resources.
    This class implements a generic update pattern for resources using Pydantic models(for data validation and serialization).
    """

    RESOURCE_NAME: str = ""
    MODEL: Optional[Type[BaseModel]] = None
    REQUIRE_GRAPH_GUID: bool = True
    REQUIRE_TENANT: bool = True

    @classmethod
    def update(cls, resource_guid: str, **kwargs) -> "BaseModel":
        """
        Update a specific instance of the resource by its ID.
        """
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        graph_id = client.graph_guid
        if cls.REQUIRE_GRAPH_GUID and not graph_id:
            raise ValueError(GRAPH_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id, resource_guid)
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, resource_guid)
        )

        if cls.MODEL is not None:
            data = cls.MODEL(**kwargs).model_dump(
                mode="json", by_alias=True, exclude_unset=True, exclude_defaults=True
            )
        print(data)
        instance = client.request("PUT", url, json=data)

        return cls.MODEL.model_validate(instance) if cls.MODEL else instance


class DeletableAPIResource:
    """
    A mixin class for deleting resources.
    This class implements a generic delete pattern for resources for a specific resource.
    """

    RESOURCE_NAME: str = ""
    REQUIRE_GRAPH_GUID: bool = True
    REQUIRE_TENANT: bool = True

    @classmethod
    def delete(cls, resource_guid: str, **kwargs) -> None:
        """
        Delete a resource by its ID.
        """
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        graph_id = client.graph_guid
        if cls.REQUIRE_GRAPH_GUID and not graph_id:
            raise ValueError(GRAPH_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id, resource_guid, **kwargs)
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, resource_guid, **kwargs)
        )

        client.request("DELETE", url)


class DeleteMultipleAPIResource:
    """
    A mixin class for deleting multiple resources.
    This class implements a generic delete pattern for resources for a specific resource.
    """

    RESOURCE_NAME: str = ""
    REQUIRE_GRAPH_GUID: bool = True
    REQUIRE_TENANT: bool = True

    @classmethod
    def delete_multiple(cls, resource_guid: List[str]) -> None:
        """
        Delete multiple resources by their IDs.
        """
        if not isinstance(resource_guid, list):
            raise TypeError("Input must be a list of IDs")

        if not resource_guid:
            return

        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        graph_id = client.graph_guid if cls.REQUIRE_GRAPH_GUID else None

        if cls.REQUIRE_GRAPH_GUID and not graph_id:
            raise ValueError(GRAPH_REQUIRED_ERROR)

        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id, "multiple")
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, "multiple")
        )

        client.request(
            "DELETE",
            url,
            json=resource_guid,
            headers=JSON_CONTENT_TYPE,
        )


class DeleteAllAPIResource:
    """
    A mixin class for deleting all resources of a given type.
    This class implements a generic delete pattern for resources for a specific resource.
    """

    RESOURCE_NAME: str = ""
    REQUIRE_GRAPH_GUID: bool = True
    REQUIRE_TENANT: bool = True

    @classmethod
    def delete_all(cls) -> None:
        """
        Delete all resources of a given type.
        """
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        graph_id = client.graph_guid if cls.REQUIRE_GRAPH_GUID else None
        graph_id = str(uuid.UUID(str(graph_id))).lower()

        if cls.REQUIRE_GRAPH_GUID and not graph_id:
            raise ValueError(GRAPH_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id, "all")
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, "all")
        )

        client.request("DELETE", url, headers=JSON_CONTENT_TYPE)


class AllRetrievableAPIResource:
    """
    A mixin class for retrieving all resources of a given type.
    This class implements a generic retrieval pattern for resources using Pydantic models(for data validation and deserialization).
    """

    RESOURCE_NAME: str = ""
    MODEL: Optional[Optional[Type[BaseModel]]] = None
    REQUIRE_GRAPH_GUID: bool = True
    REQUIRE_TENANT: bool = True

    @classmethod
    def retrieve_all(
        cls,
        max_keys: Optional[int] = None,
        skip: Optional[int] = None,
        order: Optional[str] = None,
        continuation_token: Optional[str] = None,
    ) -> EnumerationResultModel:
        """
        Retrieve instances of the resource as a paginated EnumerationResult envelope.

        Args:
            max_keys (int, optional): Maximum number of results (1-1000,
                server default 1000). Maps to the ``max-keys`` query parameter.
            skip (int, optional): Number of records to skip (server default 0).
            order (str | EnumerationOrder_Enum, optional): Enumeration order.
            continuation_token (str, optional): Continuation token GUID from a
                previous page. Maps to the ``token`` query parameter.

        Returns:
            EnumerationResultModel: Envelope whose ``objects`` are validated
            against MODEL when defined; also carries ``total_records``,
            ``records_remaining``, ``continuation_token``, and ``end_of_results``.
        """
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        graph_id = client.graph_guid
        if cls.REQUIRE_GRAPH_GUID and not graph_id:
            raise ValueError(GRAPH_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        params = _pagination_params(max_keys, skip, order, continuation_token)
        url = (
            _get_url(cls, tenant, graph_id, **params)
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, **params)
        )
        instances = client.request("GET", url)

        return parse_enumeration_result(instances, cls.MODEL)


class SearchableAPIResource:
    """
    Provides a search method to search for resources based on criteria.
    This class implements a flexible search pattern against resources
    using request/response models for validation and serialization.
    """

    RESOURCE_NAME: str = ""
    SEARCH_MODELS: Optional[
        tuple[Optional[type[BaseModel]], Optional[type[BaseModel]]]
    ] = None
    REQUIRE_TENANT: bool = True

    @classmethod
    def search(cls, graph_id: str = None, **data) -> BaseModel:
        """
        Search for resources based on the provided criteria.

        The keyword arguments are sent as the request body using their wire names (for example Ordering, Expr,
        Labels, Tags, and DataQuery, the full-text query over the Data property on LiteGraph Server 10.3 or later).
        Ordering "Relevance" with a non-empty DataQuery ranks results by TF-IDF score and sets TextScore on each one.
        """
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = (
            _get_url(cls, tenant, graph_id, "search")
            if graph_id and cls.REQUIRE_GRAPH_GUID
            else _get_url(cls, tenant, "search")
        )
        result_model = cls.SEARCH_MODELS[1]

        instance = client.request(
            "POST", url, data=json.dumps(data).encode(), headers=JSON_CONTENT_TYPE
        )
        return result_model(**instance)


class ReadFirstAPIResource:
    """
    Provides a read_first method that returns the first resource matching a search request
    (``POST .../{resource}/first``), or None when nothing matches.
    """

    RESOURCE_NAME: str = ""
    MODEL: Optional[Type[BaseModel]] = None
    REQUIRE_GRAPH_GUID: bool = True
    REQUIRE_TENANT: bool = True

    @classmethod
    def read_first(cls, graph_id: str = None, **data) -> Optional[BaseModel]:
        """
        Read the first resource that matches the provided criteria.

        The keyword arguments are sent as the request body using their wire names, as for search: Name, Labels,
        Tags, Expr, DataQuery (full-text query over the Data property; LiteGraph Server 10.3 or later), Ordering,
        IncludeData, and IncludeSubordinates. Ordering decides which match is first; "Relevance" with a non-empty
        DataQuery returns the highest TF-IDF match, which then carries text_score (TextScore).

        Args:
            graph_id (str, optional): Graph GUID for graph-scoped resources (nodes, edges). Defaults to the
                client's graph GUID; ignored for graphs.

        Returns:
            BaseModel | None: The first match validated against MODEL, or None when nothing matches (the server
            answers 404 NotFound), as in the C# SDK.

        Raises:
            ValueError: If the tenant GUID, or for graph-scoped resources the graph GUID, is not available.
            SdkException: For any other error response (for example BadRequestError for an invalid DataQuery).
        """
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        if cls.REQUIRE_GRAPH_GUID:
            graph_id = graph_id or client.graph_guid
            if not graph_id:
                raise ValueError(GRAPH_REQUIRED_ERROR)
            url = _get_url(cls, tenant, graph_id, "first")
        else:
            url = _get_url(cls, tenant, "first")

        try:
            instance = client.request(
                "POST", url, data=json.dumps(data).encode(), headers=JSON_CONTENT_TYPE
            )
        except ResourceNotFoundError:
            return None
        return cls.MODEL.model_validate(instance) if cls.MODEL else instance


class EnumerableAPIResource:
    """
    Provides an enumerate method for the v2.0 enumeration routes (``POST /v2.0/.../{resource}``), which take an
    EnumerationRequestModel body and return an EnumerationResult envelope.
    """

    RESOURCE_NAME: str = ""
    MODEL: Optional[Type[BaseModel]] = None
    REQUIRE_GRAPH_GUID: bool = True
    REQUIRE_TENANT: bool = True

    @classmethod
    def enumerate(
        cls,
        graph_id: str = None,
        request: Optional[Union[EnumerationRequestModel, dict]] = None,
        **kwargs,
    ) -> EnumerationResultModel:
        """
        Enumerate resources one page at a time with a v2.0 enumeration request.

        Pass either ``request`` (an EnumerationRequestModel or a dict) or the request fields as keyword arguments
        (snake_case names such as ``data_query`` or wire names such as ``DataQuery``): ordering, max_results, skip,
        continuation_token, include_data, include_subordinates, labels, tags, expr, and data_query. Fields left
        unset are not sent and take the server defaults. With ordering "Relevance" (which requires a non-empty
        data_query) objects carry text_score and continuation tokens follow the ranked order.

        Args:
            graph_id (str, optional): Graph GUID for graph-scoped resources (nodes, edges). Defaults to the
                client's graph GUID; ignored for graphs.
            request (EnumerationRequestModel | dict, optional): The enumeration request.

        Returns:
            EnumerationResultModel: Envelope whose ``objects`` are validated against MODEL, with
            ``total_records``, ``records_remaining``, ``end_of_results``, and ``continuation_token``.

        Raises:
            TypeError: If both ``request`` and keyword arguments are given, or ``request`` has an unsupported type.
            ValueError: If the tenant GUID, or for graph-scoped resources the graph GUID, is not available, or a
                field is out of range.
        """
        if request is not None and kwargs:
            raise TypeError("Pass either request or keyword arguments, not both")
        if request is None:
            request = EnumerationRequestModel(**kwargs)
        elif isinstance(request, dict):
            request = EnumerationRequestModel(**request)
        elif not isinstance(request, EnumerationRequestModel):
            raise TypeError("request must be an EnumerationRequestModel or a dict")

        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        if cls.REQUIRE_GRAPH_GUID:
            graph_id = graph_id or client.graph_guid
            if not graph_id:
                raise ValueError(GRAPH_REQUIRED_ERROR)
            url = _get_url_v2(cls, tenant, graph_id)
        else:
            url = _get_url_v2(cls, tenant)

        data = request.model_dump(mode="json", by_alias=True, exclude_none=True)
        response = client.request("POST", url, json=data, headers=JSON_CONTENT_TYPE)
        return parse_enumeration_result(response, cls.MODEL)


class ExportGexfMixin:
    """
    Export a graph to GEXF format.
    """

    RESOURCE_NAME: str = ""
    MODEL: Optional[Type[BaseModel]] = None
    REQUIRE_TENANT: bool = True

    @classmethod
    def export_gexf(cls, graph_id: str, **params: Dict[str, Any]) -> str:
        client = get_client()
        if cls.REQUIRE_TENANT and client.tenant_guid is None:
            raise ValueError(TENANT_REQUIRED_ERROR)
        tenant = client.tenant_guid if cls.REQUIRE_TENANT else None
        url = _get_url(cls, tenant, graph_id, "export", "gexf", **params)
        response = client.request("GET", url)
        try:
            return response.decode("utf-8")
        except Exception as e:
            log_error(Severity_Enum.Error.value, f"Error exporting GEXF: {response}")
            raise SdkException("Error exporting GEXF") from e
