from typing import List, Optional

from pydantic import BaseModel, ConfigDict, Field

from ..enums.enumeration_order_enum import EnumerationOrder_Enum
from ..models.expression import ExprModel
from ..models.graphs import GraphModel


class SearchRequestGraph(BaseModel):
    """
    Search request for graphs.

    data_query is an optional full-text query over the Data property (alias DataQuery; requires LiteGraph
    Server 10.3 or later). None means no text filter. Words are ANDed (alpha beta); double quotes match a
    phrase ("new york"); a trailing * matches a prefix of at least 2 characters (eng*); uppercase OR between
    two terms matches either and binds tighter than the implicit AND. Matching is case-insensitive, diacritics
    are not folded, and any character that is not a letter or digit separates words. Only JSON string values
    are searched. Maximum 1024 characters / 32 terms; an invalid query is rejected with HTTP 400.

    Set ordering to EnumerationOrder_Enum.Relevance ("Relevance") together with a non-empty data_query to rank
    results by TF-IDF score (highest first, ties by GUID ascending); each returned object then carries text_score
    (TextScore). Relevance without a data_query, or with more matches than the server ranks (default 10,000), is
    rejected with HTTP 400.
    """

    ordering: EnumerationOrder_Enum = Field(
        EnumerationOrder_Enum.CreatedDescending, alias="Ordering"
    )  # Default ordering
    expr: Optional[ExprModel] = Field(None, alias="Expr")  # Optional Expression
    labels: Optional[List] = Field(None, alias="Labels")  # Optional Labels
    tags: Optional[dict] = Field(None, alias="Tags")  # Optional Tags
    data_query: Optional[str] = Field(None, alias="DataQuery")  # Optional full-text query over Data


class SearchResultGraph(BaseModel):
    """
    Search result for graphs.
    """

    graphs: Optional[List[GraphModel]] = Field(None, alias="Graphs")
    model_config = ConfigDict(
        from_attributes=True,
        json_encoders={Optional[List]: lambda v: v or None},
        exclude_none=True,
    )
