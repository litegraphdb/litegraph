from enum import Enum


class EnumerationOrder_Enum(str, Enum):
    """
    Enumeration order
    """
    CreatedAscending = "CreatedAscending"
    CreatedDescending = "CreatedDescending"
    NameAscending = "NameAscending"
    NameDescending = "NameDescending"
    GuidAscending = "GuidAscending"
    GuidDescending = "GuidDescending"
    CostAscending = "CostAscending"
    CostDescending = "CostDescending"
    MostConnected = "MostConnected"
    LeastConnected = "LeastConnected"
    Relevance = "Relevance"  # Requires a non-empty DataQuery (LiteGraph Server 10.3+); ranks by TF-IDF score
