from .release_stock import ReleaseStock
from .request_payment import RequestPayment
from .reserve_stock import ReserveStock

type ICommand = ReleaseStock | RequestPayment | ReserveStock
