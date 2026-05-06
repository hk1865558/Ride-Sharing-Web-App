let selectedRide = null;
let currentBookingId = 0;
let currentRideFare = 0;
let currentRideDetails = null;
let html5QrCode = null;
let customerConnection = null;
let currentCustomerReceipt = null;

// ========== FAMOUS ROUTES ==========
const customerRoutes = [
    { id: 1, name: "Saddar → Commercial Market", from: "Saddar Rawalpindi", to: "Commercial Market Rawalpindi", distance: 5, time: 15, price: 75 },
    { id: 2, name: "Commercial Market → Akalgarh", from: "Commercial Market Rawalpindi", to: "Akalgarh Rawalpindi", distance: 8, time: 20, price: 120 },
    { id: 3, name: "Akalgarh → Sixth Road", from: "Akalgarh Rawalpindi", to: "Sixth Road Rawalpindi", distance: 6, time: 15, price: 90 },
    { id: 4, name: "Sixth Road → Raja Bazar", from: "Sixth Road Rawalpindi", to: "Raja Bazar Rawalpindi", distance: 4, time: 10, price: 60 },
    { id: 5, name: "Raja Bazar → Tench Bhatta", from: "Raja Bazar Rawalpindi", to: "Tench Bhatta Rawalpindi", distance: 7, time: 18, price: 105 },
    { id: 6, name: "Tench Bhatta → Pir Wadhai", from: "Tench Bhatta Rawalpindi", to: "Pir Wadhai Rawalpindi", distance: 5, time: 12, price: 75 },
    { id: 7, name: "Pir Wadhai → Chaklala Scheme 3", from: "Pir Wadhai Rawalpindi", to: "Chaklala Scheme 3 Rawalpindi", distance: 6, time: 15, price: 90 },
    { id: 8, name: "Chaklala Scheme 3 → New Town", from: "Chaklala Scheme 3 Rawalpindi", to: "New Town Rawalpindi", distance: 4, time: 10, price: 60 },
    { id: 9, name: "New Town → Khanna Pul", from: "New Town Rawalpindi", to: "Khanna Pul Rawalpindi", distance: 8, time: 20, price: 120 },
    { id: 10, name: "Khanna Pul → Saddar", from: "Khanna Pul Rawalpindi", to: "Saddar Rawalpindi", distance: 10, time: 25, price: 150 }
];

function loadRoutes() {
    var html = '';
    for (var i = 0; i < customerRoutes.length; i++) {
        var route = customerRoutes[i];
        html += '<div class="col-md-6 col-lg-4 mb-3">';
        html += '<div class="card h-100 shadow-sm" style="background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); cursor: pointer;" onclick="selectRoute(\'' + route.from + '\', \'' + route.to + '\')">';
        html += '<div class="card-body text-white">';
        html += '<h6 class="fw-bold"><i class="fas fa-fire me-1"></i> ' + route.name + '</h6>';
        html += '<p class="small opacity-75 mb-1"><i class="fas fa-map-marker-alt me-1"></i> ' + route.from + ' → ' + route.to + '</p>';
        html += '<p class="small opacity-75 mb-1"><i class="fas fa-road me-1"></i> ' + route.distance + ' km | ' + route.time + ' mins</p>';
        html += '<p class="fw-bold mb-2"><i class="fas fa-rupee-sign me-1"></i> Rs. ' + route.price + '</p>';
        html += '<span class="badge bg-light text-dark">' + (100 - route.distance) + '% Popular</span>';
        html += '</div></div></div>';
    }
    var routesList = document.getElementById('routesList');
    if (routesList) routesList.innerHTML = html;
}

function selectRoute(from, to) {
    var sourceDropdown = document.getElementById('sourceDropdown');
    var destinationDropdown = document.getElementById('destinationDropdown');
    if (sourceDropdown) sourceDropdown.value = from;
    if (destinationDropdown) destinationDropdown.value = to;
    alert('✅ Route Selected!\n\n📍 From: ' + from + '\n📍 To: ' + to + '\n\nClick "Search Rides" to find available rides on this route!');
    searchRides();
}

// ========== SEARCH RIDES ==========
async function searchRides() {
    var source = document.getElementById('sourceDropdown') ? document.getElementById('sourceDropdown').value : '';
    var destination = document.getElementById('destinationDropdown') ? document.getElementById('destinationDropdown').value : '';
    var date = document.getElementById('date') ? document.getElementById('date').value : '';

    if (!source || !destination) {
        alert('❌ Please select both From and To locations!');
        return;
    }

    try {
        var response = await fetch('/Customer/SearchRides?source=' + encodeURIComponent(source) + '&destination=' + encodeURIComponent(destination) + '&date=' + date);
        var rides = await response.json();
        var container = document.getElementById('ridesList');

        if (!container) return;

        if (rides.length === 0) {
            container.innerHTML = '<div class="col-12 text-center py-5 text-muted"><i class="fas fa-car fa-3x mb-3 opacity-25"></i><p>No rides found on this route. Try different locations or date.</p></div>';
            return;
        }

        container.innerHTML = '';
        for (var i = 0; i < rides.length; i++) {
            var ride = rides[i];
            container.innerHTML += `
                <div class="col-md-6 col-lg-4 mb-3">
                    <div class="card h-100 shadow-sm border-0">
                        <div class="card-body">
                            <div class="d-flex justify-content-between align-items-start mb-2">
                                <h6 class="fw-bold text-primary"><i class="fas fa-car me-2"></i>${escapeHtml(ride.driverName)}</h6>
                                <span class="badge bg-warning">${ride.availableSeats} seats</span>
                            </div>
                            <p class="small text-muted mb-1"><i class="fas fa-car-side me-1"></i> ${escapeHtml(ride.carModel)} - ${escapeHtml(ride.carNumber)}</p>
                            <p class="small mb-1"><i class="fas fa-map-marker-alt text-danger me-1"></i> ${escapeHtml(ride.source)}</p>
                            <p class="small mb-1"><i class="fas fa-flag-checkered text-success me-1"></i> ${escapeHtml(ride.destination)}</p>
                            <p class="small mb-2"><i class="fas fa-clock me-1"></i> ${new Date(ride.departureTime).toLocaleString()}</p>
                            <p class="fw-bold text-success mb-3"><i class="fas fa-rupee-sign me-1"></i> Rs. ${ride.price}/seat</p>
                            <div class="text-center mt-2">
                                <button class="btn btn-primary btn-sm px-4 py-2" onclick='openBookingModal(${JSON.stringify(ride).replace(/'/g, "\\'")})'>Book Ride</button>
                            </div>
                        </div>
                    </div>
                </div>
            `;
        }
    } catch (error) {
        console.error('Search error:', error);
        var ridesList = document.getElementById('ridesList');
        if (ridesList) ridesList.innerHTML = '<div class="col-12 text-center py-5 text-danger">Error loading rides</div>';
    }
}

// ========== BOOKING MODAL ==========
function openBookingModal(ride) {
    selectedRide = ride;
    var departureDate = new Date(ride.departureTime);
    var formattedDate = departureDate.toLocaleString();
    var modalBody = document.getElementById('modalBody');

    if (!modalBody) return;

    modalBody.innerHTML = `
        <div class="mb-3">
            <div class="row mb-2"><div class="col-5 fw-semibold text-primary">Driver:</div><div class="col-7">${escapeHtml(ride.driverName)}</div></div>
            <div class="row mb-2"><div class="col-5 fw-semibold text-primary">Car:</div><div class="col-7">${escapeHtml(ride.carModel)} - ${escapeHtml(ride.carNumber)}</div></div>
            <div class="row mb-2"><div class="col-5 fw-semibold text-primary">From:</div><div class="col-7">${escapeHtml(ride.source)}</div></div>
            <div class="row mb-2"><div class="col-5 fw-semibold text-primary">To:</div><div class="col-7">${escapeHtml(ride.destination)}</div></div>
            <div class="row mb-2"><div class="col-5 fw-semibold text-primary">Departure:</div><div class="col-7">${formattedDate}</div></div>
            <div class="row mb-3"><div class="col-5 fw-semibold text-primary">Price per seat:</div><div class="col-7 text-success fw-bold">Rs. ${ride.price}</div></div>
        </div>
        <div class="mb-3"><label class="form-label fw-semibold">Number of Seats:</label><input type="number" id="seats" class="form-control" min="1" max="${ride.availableSeats}" value="1" /></div>
        <div class="mb-3"><label class="form-label fw-semibold">Pickup Location:</label><input type="text" id="pickup" class="form-control" value="${escapeHtml(ride.source)}" readonly style="background-color: #e9ecef;" /></div>
        <div class="mb-3"><label class="form-label fw-semibold">Drop Location:</label><input type="text" id="drop" class="form-control" value="${escapeHtml(ride.destination)}" readonly style="background-color: #e9ecef;" /></div>
        <div class="alert alert-success text-center fw-bold">Total Fare: Rs. <span id="totalFare">${ride.price}</span></div>
    `;

    var seatsInput = document.getElementById('seats');
    if (seatsInput) {
        seatsInput.addEventListener('change', function () {
            var totalFareSpan = document.getElementById('totalFare');
            if (totalFareSpan && selectedRide) {
                totalFareSpan.innerText = selectedRide.price * parseInt(this.value);
            }
        });
    }

    var bookingModal = new bootstrap.Modal(document.getElementById('bookingModal'));
    bookingModal.show();
}

// Confirm booking button handler
document.addEventListener('DOMContentLoaded', function () {
    var confirmBtn = document.getElementById('confirmBookingBtn');
    if (confirmBtn) {
        confirmBtn.onclick = async function () {
            var seatsInput = document.getElementById('seats');
            var pickupInput = document.getElementById('pickup');
            var dropInput = document.getElementById('drop');

            if (!seatsInput || !pickupInput || !dropInput) return;

            var seats = parseInt(seatsInput.value);
            var pickup = pickupInput.value;
            var drop = dropInput.value;

            if (!selectedRide) {
                alert('❌ No ride selected!');
                return;
            }

            var btn = document.getElementById('confirmBookingBtn');
            var originalHtml = btn.innerHTML;
            btn.innerHTML = '<span class="spinner-border spinner-border-sm me-2"></span>Booking...';
            btn.disabled = true;

            try {
                var response = await fetch('/Customer/BookRide', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        rideId: selectedRide.rideId,
                        seats: seats,
                        pickupLocation: pickup,
                        dropLocation: drop
                    })
                });
                var result = await response.json();

                if (result.success) {
                    alert('✅ ' + result.message);
                    var modal = bootstrap.Modal.getInstance(document.getElementById('bookingModal'));
                    if (modal) modal.hide();
                    location.reload();
                } else {
                    alert('❌ ' + result.message);
                }
            } catch (error) {
                console.error('Booking error:', error);
                alert('❌ Network error. Please try again.');
            } finally {
                btn.innerHTML = originalHtml;
                btn.disabled = false;
            }
        };
    }
});

// ========== CANCEL RIDE ==========
async function cancelRide(bookingId) {
    var reason = prompt('Enter cancellation reason:');
    if (!reason) return;

    var response = await fetch('/Customer/CancelRide', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ bookingId: bookingId, cancellationReason: reason })
    });
    var result = await response.json();
    alert(result.message);
    if (result.success) location.reload();
}

// ========== QR SCANNER ==========
async function scanQRCode(bookingId, fare) {
    currentBookingId = bookingId;
    currentRideFare = fare;

    try {
        var response = await fetch('/Customer/GetRideStatus?bookingId=' + bookingId);
        var result = await response.json();
        if (result.success) {
            currentRideDetails = result;
            var paymentRideDetails = document.getElementById('paymentRideDetails');
            if (paymentRideDetails) {
                paymentRideDetails.innerHTML = `
                    <p><strong>Driver:</strong> ${escapeHtml(result.driverName)}</p>
                    <p><strong>From:</strong> ${escapeHtml(result.pickup)}</p>
                    <p><strong>To:</strong> ${escapeHtml(result.drop)}</p>
                    <p><strong>Fare:</strong> Rs. ${fare}</p>
                `;
            }
        }
    } catch (error) {
        console.error('Error getting ride details:', error);
    }

    var cameraMessage = document.getElementById('cameraPermissionMessage');
    var scannerInstruction = document.getElementById('scannerInstruction');
    var scannerStatus = document.getElementById('scannerStatus');

    if (cameraMessage) cameraMessage.style.display = 'none';
    if (scannerInstruction) scannerInstruction.style.display = 'block';

    var qrResult = document.getElementById('qr-result');
    if (qrResult) qrResult.innerHTML = '';
    if (scannerStatus) scannerStatus.innerHTML = '<span class="badge bg-secondary">Starting camera...</span>';

    var modalElement = document.getElementById('qrScannerModal');
    var modal = new bootstrap.Modal(modalElement);
    modal.show();

    if (html5QrCode) {
        try {
            await html5QrCode.stop();
        } catch (e) { }
    }

    html5QrCode = new Html5Qrcode("qr-reader");

    var onScanSuccess = function (decodedText, decodedResult) {
        console.log("QR Code detected:", decodedText);
        html5QrCode.stop();

        if (decodedText && decodedText.includes('RIDE:' + currentBookingId)) {
            if (qrResult) qrResult.innerHTML = '<div class="alert alert-success">✅ QR Code verified! Please confirm payment.</div>';
            modal.hide();
            var paymentModal = new bootstrap.Modal(document.getElementById('paymentModal'));
            paymentModal.show();
        } else {
            if (qrResult) qrResult.innerHTML = '<div class="alert alert-danger">❌ Invalid QR Code. Please scan the correct QR code from the driver.</div>';
            setTimeout(function () {
                if (confirm('QR code not recognized. Do you want to try again?')) {
                    scanQRCode(currentBookingId, currentRideFare);
                } else {
                    modal.hide();
                }
            }, 2000);
        }
    };

    var onScanError = function (errorMessage) {
        console.log("Scan error:", errorMessage);
        if (scannerStatus) scannerStatus.innerHTML = '<span class="badge bg-warning">Scanning...</span>';
    };

    html5QrCode.start(
        { facingMode: "environment" },
        { fps: 10, qrbox: { width: 250, height: 250 } },
        onScanSuccess,
        onScanError
    ).then(function () {
        if (scannerStatus) scannerStatus.innerHTML = '<span class="badge bg-success">Scanner ready - Point camera at QR code</span>';
    }).catch(function (err) {
        console.error("Failed to start scanner:", err);
        if (qrResult) qrResult.innerHTML = '<div class="alert alert-warning">⚠️ ' + err.message + '</div>';
        if (err.toString().includes('NotAllowedError')) {
            if (cameraMessage) cameraMessage.style.display = 'block';
            if (scannerInstruction) scannerInstruction.style.display = 'none';
            if (scannerStatus) scannerStatus.innerHTML = '<span class="badge bg-danger">Camera access denied</span>';
        }
    });
}

function stopQRScanner() {
    if (html5QrCode && html5QrCode.isScanning) {
        html5QrCode.stop().catch(function (e) { });
    }
}

// ========== PAYMENT NOTIFICATION ==========
document.addEventListener('DOMContentLoaded', function () {
    var confirmPaymentBtn = document.getElementById('confirmPaymentBtn');
    if (confirmPaymentBtn) {
        confirmPaymentBtn.onclick = async function () {
            var selectedPayment = document.querySelector('input[name="paymentMethodRadio"]:checked');

            if (!selectedPayment) {
                alert('❌ Please select a payment method!');
                return;
            }

            var paymentMethod = selectedPayment.value;
            var btn = document.getElementById('confirmPaymentBtn');
            var originalHtml = btn.innerHTML;
            btn.innerHTML = '<span class="spinner-border spinner-border-sm me-2"></span>Sending...';
            btn.disabled = true;

            try {
                var response = await fetch('/Customer/SendPaymentNotification', {
                    method: 'POST',
                    headers: { 'Content-Type': 'application/json' },
                    body: JSON.stringify({
                        bookingId: currentBookingId,
                        paymentMethod: paymentMethod,
                        fare: currentRideFare
                    })
                });
                var result = await response.json();

                var paymentModal = bootstrap.Modal.getInstance(document.getElementById('paymentModal'));
                if (paymentModal) paymentModal.hide();

                if (result.success) {
                    alert('✅ Payment notification sent to driver!\n\nDriver will confirm payment shortly.');
                    location.reload();
                } else {
                    alert('❌ ' + result.message);
                }
            } catch (error) {
                console.error('Payment error:', error);
                alert('❌ Network error. Please try again.');
            } finally {
                btn.innerHTML = originalHtml;
                btn.disabled = false;
            }
        };
    }
});

// ========== SIGNALR FOR REAL-TIME UPDATES ==========
function initCustomerSignalR() {
    if (typeof signalR === "undefined") {
        console.log("SignalR not loaded yet, retrying...");
        setTimeout(initCustomerSignalR, 1000);
        return;
    }

    customerConnection = new signalR.HubConnectionBuilder()
        .withUrl("/rideHub")
        .configureLogging(signalR.LogLevel.Information)
        .build();

    customerConnection.start().catch(function (err) {
        console.error("SignalR connection error: ", err);
        setTimeout(initCustomerSignalR, 5000);
    });

    customerConnection.on("PaymentConfirmed", function (bookingId, receiptNumber) {
        console.log("Payment confirmed for booking:", bookingId);

        var scanBtn = document.getElementById('scanQrBtn_' + bookingId);
        var viewBtn = document.getElementById('viewReceiptBtn_' + bookingId);
        var cancelBtn = document.getElementById('cancelBtn_' + bookingId);
        var statusSpan = document.getElementById('status_' + bookingId);

        if (scanBtn) scanBtn.style.display = 'none';
        if (viewBtn) viewBtn.style.display = 'inline-block';
        if (cancelBtn) cancelBtn.style.display = 'none';
        if (statusSpan) statusSpan.innerHTML = '<span class="badge bg-info">Completed</span>';

        showCustomerToast("Payment Confirmed", "Your payment has been confirmed! Receipt #: " + receiptNumber);
    });
}

function showCustomerToast(title, message) {
    var toastHtml = '<div class="toast show position-fixed bottom-0 end-0 m-3" style="z-index: 9999;" data-bs-autohide="true" data-bs-delay="5000">';
    toastHtml += '<div class="toast-header bg-success text-white">';
    toastHtml += '<strong class="me-auto">' + title + '</strong>';
    toastHtml += '<button type="button" class="btn-close btn-close-white" data-bs-dismiss="toast"></button>';
    toastHtml += '</div>';
    toastHtml += '<div class="toast-body">' + message + '</div>';
    toastHtml += '</div>';

    $('body').append(toastHtml);
    var toastEl = $('.toast').last()[0];
    var toast = new bootstrap.Toast(toastEl);
    toast.show();
    $(toastEl).on('hidden.bs.toast', function () { $(this).remove(); });
}

// ========== VIEW RECEIPT ==========
async function viewCustomerReceipt(bookingId) {
    try {
        var res = await fetch('/Customer/GetReceiptByBooking?bookingId=' + bookingId);
        var receipt = await res.json();

        if (receipt.success) {
            currentCustomerReceipt = receipt;

            var html = `
                <div class="text-center">
                    <i class="fas fa-check-circle text-success fa-3x"></i>
                    <h5 class="mt-2">Payment Receipt</h5>
                    <p class="text-muted small">Thank you for riding with us!</p>
                </div>
                <hr>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Receipt Number:</div>
                    <div class="col-7"><code>${escapeHtml(receipt.receiptNumber)}</code></div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Receipt ID:</div>
                    <div class="col-7">#${receipt.receiptId}</div>
                </div>
                <hr>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Driver Name:</div>
                    <div class="col-7">${escapeHtml(receipt.driverName)}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Driver Phone:</div>
                    <div class="col-7">${escapeHtml(receipt.driverPhone)}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Vehicle:</div>
                    <div class="col-7">${escapeHtml(receipt.carModel)} (${escapeHtml(receipt.carNumber)})</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Vehicle Color:</div>
                    <div class="col-7">${escapeHtml(receipt.carColor || 'N/A')}</div>
                </div>
                <hr>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Pickup Location:</div>
                    <div class="col-7">${escapeHtml(receipt.pickupLocation)}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Drop Location:</div>
                    <div class="col-7">${escapeHtml(receipt.dropLocation)}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Route:</div>
                    <div class="col-7">${escapeHtml(receipt.source)} to ${escapeHtml(receipt.destination)}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Ride Date:</div>
                    <div class="col-7">${new Date(receipt.rideDate).toLocaleString()}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Seats Booked:</div>
                    <div class="col-7">${receipt.seatsBooked}</div>
                </div>
                <hr>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Fare Amount:</div>
                    <div class="col-7 text-success fw-bold h5">Rs. ${receipt.fare.toLocaleString()}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Payment Method:</div>
                    <div class="col-7">
                        <span class="badge bg-info">${escapeHtml(receipt.paymentMethod)}</span>
                    </div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Payment Date:</div>
                    <div class="col-7">${new Date(receipt.paymentDate).toLocaleString()}</div>
                </div>
                <hr>
                <div class="text-center text-muted small">
                    <i class="fas fa-star text-warning"></i> Thank you for choosing RideShare!
                    <br>For support, contact: support@rideshare.com
                </div>
            `;

            var receiptBody = document.getElementById('customerReceiptBody');
            if (receiptBody) receiptBody.innerHTML = html;

            var receiptModal = new bootstrap.Modal(document.getElementById('customerReceiptModal'));
            receiptModal.show();
        } else {
            alert('Receipt not found for this ride');
        }
    } catch (error) {
        console.error('Error fetching receipt:', error);
        alert('Error loading receipt. Please try again.');
    }
}

function printCustomerReceipt() {
    if (!currentCustomerReceipt) {
        alert('No receipt to print');
        return;
    }

    var content = document.getElementById('customerReceiptBody');
    if (!content) return;

    var printWindow = window.open('', '_blank');

    if (!printWindow) {
        alert('Please allow pop-ups to print the receipt');
        return;
    }

    var htmlContent = '<!DOCTYPE html>\n';
    htmlContent += '<html>\n';
    htmlContent += '<head>\n';
    htmlContent += '<title>Payment Receipt - RideShare</title>\n';
    htmlContent += '<link href="https://cdn.jsdelivr.net/npm/bootstrap@5.3.0/dist/css/bootstrap.min.css" rel="stylesheet">\n';
    htmlContent += '<link rel="stylesheet" href="https://cdnjs.cloudflare.com/ajax/libs/font-awesome/6.0.0/css/all.min.css">\n';
    htmlContent += '<style>\n';
    htmlContent += 'body { padding: 20px; }\n';
    htmlContent += '@media print {\n';
    htmlContent += 'body { padding: 0; }\n';
    htmlContent += '.no-print { display: none; }\n';
    htmlContent += '}\n';
    htmlContent += '.receipt-header { text-align: center; margin-bottom: 20px; }\n';
    htmlContent += '.receipt-footer { text-align: center; margin-top: 20px; font-size: 12px; color: #666; }\n';
    htmlContent += '</style>\n';
    htmlContent += '</head>\n';
    htmlContent += '<body>\n';
    htmlContent += '<div class="container">' + content.innerHTML + '</div>\n';
    htmlContent += '<div class="receipt-footer no-print mt-3">\n';
    htmlContent += '<button class="btn btn-primary" onclick="window.print()">Print</button>\n';
    htmlContent += '<button class="btn btn-secondary ms-2" onclick="window.close()">Close</button>\n';
    htmlContent += '</div>\n';
    htmlContent += '</body>\n';
    htmlContent += '</html>';

    printWindow.document.write(htmlContent);
    printWindow.document.close();
}

// ========== POLLING FOR UPDATES (FALLBACK) ==========
function pollPaymentStatus() {
    fetch('/Customer/GetUpcomingBookings')
        .then(function (response) { return response.json(); })
        .then(function (bookings) {
            if (bookings && bookings.length > 0) {
                bookings.forEach(function (booking) {
                    if (booking.status === 'Completed') {
                        var viewBtn = document.getElementById('viewReceiptBtn_' + booking.bookingId);
                        var scanBtn = document.getElementById('scanQrBtn_' + booking.bookingId);
                        var cancelBtn = document.getElementById('cancelBtn_' + booking.bookingId);
                        var statusSpan = document.getElementById('status_' + booking.bookingId);

                        if (viewBtn && viewBtn.style.display === 'none') {
                            viewBtn.style.display = 'inline-block';
                            if (scanBtn) scanBtn.style.display = 'none';
                            if (cancelBtn) cancelBtn.style.display = 'none';
                            if (statusSpan) statusSpan.innerHTML = '<span class="badge bg-info">Completed</span>';
                        }
                    }
                });
            }
        })
        .catch(function (error) { console.error('Polling error:', error); });
}

// ========== HELPER FUNCTIONS ==========
function escapeHtml(str) {
    if (!str) return '';
    return str.replace(/[&<>]/g, function (m) {
        if (m === '&') return '&amp;';
        if (m === '<') return '&lt;';
        if (m === '>') return '&gt;';
        return m;
    });
}

// ========== INITIALIZATION ==========
document.addEventListener("DOMContentLoaded", function () {
    loadRoutes();
    initCustomerSignalR();
    pollPaymentStatus();
    setInterval(pollPaymentStatus, 10000);
});