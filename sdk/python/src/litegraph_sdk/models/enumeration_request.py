from typing import Any, Dict, List, Optional, Union

from pydantic import BaseModel, ConfigDict, Field

from ..enums.enumeration_order_enum import EnumerationOrder_Enum
from ..models.expression import ExprModel


class EnumerationRequestModel(BaseModel):
    """
    Enumeration request for the v2.0 graph, node, and edge enumeration routes
    (``POST /v2.0/tenants/{tenant}/graphs``, ``.../graphs/{graph}/nodes``, ``.../graphs/{graph}/edges``).

    Every field is optional; a field left as None is not sent, and the server applies its default.

    - ordering (Ordering): enumeration order (server default CreatedDescending). EnumerationOrder_Enum.Relevance
      requires a non-empty data_query and ranks results by TF-IDF score (highest first, ties by GUID ascending);
      each object then carries text_score (TextScore), and continuation tokens follow the ranked order.
      Relevance without a data_query is rejected with HTTP 400.
    - max_results (MaxResults): page size, 1-1000 (server default 1000).
    - skip (Skip): number of records to skip, 0 or more (server default 0).
    - continuation_token (ContinuationToken): GUID returned by a previous page.
    - include_data (IncludeData) / include_subordinates (IncludeSubordinates): include the Data property, and
      labels, tags, and vectors (server default False).
    - labels (Labels), tags (Tags), expr (Expr): filters, combined with AND. expr takes an ExprModel or a plain
      dict ({"Left": ..., "Operator": ..., "Right": ...}), so any operator the server supports can be sent.
    - data_query (DataQuery): full-text query over the string values of the Data property (LiteGraph Server 10.3
      or later). Words are ANDed (alpha beta); double quotes match a phrase ("new york"); a trailing * matches a
      prefix of at least 2 characters (eng*); uppercase OR between two terms matches either and binds tighter than
      the implicit AND. Maximum 1024 characters / 32 terms; an invalid query is rejected with HTTP 400.
    """

    ordering: Optional[EnumerationOrder_Enum] = Field(default=None, alias="Ordering")
    max_results: Optional[int] = Field(default=None, alias="MaxResults", ge=1, le=1000)
    skip: Optional[int] = Field(default=None, alias="Skip", ge=0)
    continuation_token: Optional[str] = Field(default=None, alias="ContinuationToken")
    include_data: Optional[bool] = Field(default=None, alias="IncludeData")
    include_subordinates: Optional[bool] = Field(default=None, alias="IncludeSubordinates")
    labels: Optional[List[str]] = Field(default=None, alias="Labels")
    tags: Optional[Dict[str, str]] = Field(default=None, alias="Tags")
    expr: Optional[Union[ExprModel, Dict[str, Any]]] = Field(default=None, alias="Expr")
    data_query: Optional[str] = Field(default=None, alias="DataQuery")

    model_config = ConfigDict(populate_by_name=True)
