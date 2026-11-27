(function () {
    const directionsLink = document.getElementById("storeDirectionsLink");
    const status = document.getElementById("storeDirectionsStatus");

    if (!directionsLink || !status) {
        return;
    }

    directionsLink.addEventListener("click", function (event) {
        const geolocation = navigator.geolocation;
        if (!geolocation || typeof geolocation.getCurrentPosition !== "function") {
            status.textContent = window.isSecureContext === false
                ? "Trang đang mở qua HTTP nên trình duyệt chặn GPS. Google Maps vẫn mở tới cửa hàng để bạn chọn vị trí hiện tại hoặc nhập điểm xuất phát."
                : "Trình duyệt không hỗ trợ GPS. Google Maps vẫn mở tới cửa hàng để bạn chọn vị trí hiện tại hoặc nhập điểm xuất phát.";
            return;
        }

        event.preventDefault();
        const fallbackUrl = directionsLink.href;
        let mapsWindow = null;

        // Open the destination-only route during the user click so popup blockers allow it.
        try {
            mapsWindow = window.open(fallbackUrl, "_blank");
            if (mapsWindow) {
                mapsWindow.opener = null;
            }
        } catch {
            mapsWindow = null;
        }

        status.textContent = "Đang lấy vị trí hiện tại để mở chỉ đường…";
        directionsLink.setAttribute("aria-busy", "true");

        const openDirections = function (url) {
            if (mapsWindow && !mapsWindow.closed) {
                try {
                    mapsWindow.location.href = url;
                    return;
                } catch {
                    // Fall through to the current tab if the new tab cannot be updated.
                }
            }

            window.location.assign(url);
        };

        const openFallback = function (message) {
            status.textContent = message;
            directionsLink.removeAttribute("aria-busy");
            if (!mapsWindow) {
                openDirections(fallbackUrl);
            }
        };

        try {
            geolocation.getCurrentPosition(
                function (position) {
                    const directionsUrl = new URL(fallbackUrl);
                    directionsUrl.searchParams.set(
                        "origin",
                        position.coords.latitude + "," + position.coords.longitude
                    );
                    status.textContent = "Đã mở chỉ đường từ vị trí hiện tại trong Google Maps.";
                    directionsLink.removeAttribute("aria-busy");
                    openDirections(directionsUrl.toString());
                },
                function (error) {
                    let message = "Không lấy được vị trí. Google Maps đang mở tới cửa hàng; bạn có thể nhập điểm xuất phát thủ công.";
                    if (error && error.code === error.PERMISSION_DENIED) {
                        message = "Bạn chưa cấp quyền vị trí. Google Maps đang mở tới cửa hàng; bạn có thể nhập điểm xuất phát thủ công.";
                    } else if (error && error.code === error.TIMEOUT) {
                        message = "Không nhận được vị trí kịp thời. Google Maps đang mở tới cửa hàng; bạn có thể nhập điểm xuất phát thủ công.";
                    }
                    openFallback(message);
                },
                {
                    enableHighAccuracy: false,
                    maximumAge: 300000,
                    timeout: 10000
                }
            );
        } catch {
            openFallback("Không thể truy cập vị trí trên trình duyệt này. Google Maps đang mở tới cửa hàng để bạn tự nhập điểm xuất phát.");
        }
    });
})();
