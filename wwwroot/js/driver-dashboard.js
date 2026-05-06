// driver-dashboard.js
var qrCodeInstances = {};
var currentReceipt = null;
var currentBookingId = 0;

// Routes data
var routes = [
    {
        id: 1,
        name: "Saddar → Commercial Market",
        from: "Saddar Rawalpindi",
        to: "Commercial Market Rawalpindi",
        distance: 5,
        time: 15,
        price: 75,
        popularity: 95
    },
    {
        id: 2,
        name: "Commercial Market → Akalgarh",
        from: "Commercial Market Rawalpindi",
        to: "Akalgarh Rawalpindi",
        distance: 8,
        time: 20,
        price: 120,
        popularity: 92
    },
    {
        id: 3,
        name: "Akalgarh → Sixth Road",
        from: "Akalgarh Rawalpindi",
        to: "Sixth Road Rawalpindi",
        distance: 6,
        time: 15,
        price: 90,
        popularity: 94
    },
    {
        id: 4,
        name: "Sixth Road → Raja Bazar",
        from: "Sixth Road Rawalpindi",
        to: "Raja Bazar Rawalpindi",
        distance: 4,
        time: 10,
        price: 60,
        popularity: 96
    },
    {
        id: 5,
        name: "Raja Bazar → Tench Bhatta",
        from: "Raja Bazar Rawalpindi",
        to: "Tench Bhatta Rawalpindi",
        distance: 7,
        time: 18,
        price: 105,
        popularity: 93
    },
    {
        id: 6,
        name: "Tench Bhatta → Pir Wadhai",
        from: "Tench Bhatta Rawalpindi",
        to: "Pir Wadhai Rawalpindi",
        distance: 5,
        time: 12,
        price: 75,
        popularity: 95
    },
    {
        id: 7,
        name: "Pir Wadhai → Chaklala Scheme 3",
        from: "Pir Wadhai Rawalpindi",
        to: "Chaklala Scheme 3 Rawalpindi",
        distance: 6,
        time: 15,
        price: 90,
        popularity: 94
    },
    {
        id: 8,
        name: "Chaklala Scheme 3 → New Town",
        from: "Chaklala Scheme 3 Rawalpindi",
        to: "New Town Rawalpindi",
        distance: 4,
        time: 10,
        price: 60,
        popularity: 96
    },
    {
        id: 9,
        name: "New Town → Khanna Pul",
        from: "New Town Rawalpindi",
        to: "Khanna Pul Rawalpindi",
        distance: 8,
        time: 20,
        price: 120,
        popularity: 92
    },
    {
        id: 10,
        name: "Khanna Pul → Saddar",
        from: "Khanna Pul Rawalpindi",
        to: "Saddar Rawalpindi",
        distance: 10,
        time: 25,
        price: 150,
        popularity: 90
    }
];

// Load routes function
function loadRoutes() {
    console.log("Loading routes...");
    var container = document.getElementById('routesList');
    if (!container) {
        console.error("routesList container not found!");
        return;
    }

    var html = '';
    for (var i = 0; i < routes.length; i++) {
        var r = routes[i];
        html += '<div class="col-md-6 col-lg-4 mb-3">';
        html += '<div class="card h-100 shadow-sm border-0" style="cursor: pointer; transition: transform 0.2s; background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);" onclick="scheduleRoute(' + r.id + ')">';
        html += '<div class="card-body text-white">';
        html += '<div class="d-flex justify-content-between align-items-start mb-2">';
        html += '<h6 class="fw-bold mb-0"><i class="fas fa-fire me-1"></i> ' + r.name + '</h6>';
        html += '</div>';
        html += '<p class="small opacity-75 mb-2 mt-2">';
        html += '<i class="fas fa-map-marker-alt me-1"></i> ' + r.from;
        html += '<i class="fas fa-arrow-right mx-1"></i> ' + r.to;
        html += '</p>';
        html += '<div class="d-flex justify-content-between align-items-center mt-2">';
        html += '<div class="small"><i class="fas fa-road me-1"></i> ' + r.distance + ' km | ' + r.time + ' mins</div>';
        html += '<div class="fw-bold"><i class="fas fa-rupee-sign me-1"></i> Rs. ' + r.price + '</div>';
        html += '</div>';
        html += '<div class="mt-3">';
        html += '<span class="badge bg-white text-primary opacity-75"><i class="fas fa-calendar-plus me-1"></i> Schedule Ride</span>';
        html += '</div>';
        html += '</div></div></div>';
    }
    container.innerHTML = html;
    console.log("Routes loaded successfully!");
}

// Schedule route function
function scheduleRoute(id) {
    console.log("Route clicked with ID:", id);
    var route = routes.find(function (r) { return r.id === id; });
    if (route) {
        console.log("Scheduling route:", route);
        var url = '/Driver/ScheduleRide?from=' + encodeURIComponent(route.from) + '&to=' + encodeURIComponent(route.to) + '&price=' + route.price;
        console.log("Redirecting to:", url);
        window.location.href = url;
    } else {
        console.error("Route not found for ID:", id);
    }
}

// Make sure DOM is loaded before running
document.addEventListener("DOMContentLoaded", function () {
    console.log("DOM loaded, initializing routes...");
    loadRoutes();
});
async function viewBookings(rideId) {
    var res = await fetch('/Driver/RideBookings?rideId=' + rideId);
    var bookings = await res.json();
    var html = '<table class="table"><thead><tr><th>Customer</th><th>Phone</th><th>Seats</th><th>Pickup</th><th>Drop</th><th>Fare</th></tr></thead><tbody>';
    for (var i = 0; i < bookings.length; i++) {
        var b = bookings[i];
        html += '<tr>';
        html += '<td>' + b.customerName + '</td>';
        html += '<td>' + b.customerPhone + '</td>';
        html += '<td>' + b.seatsBooked + '</td>';
        html += '<td>' + b.pickupLocation + '</td>';
        html += '<td>' + b.dropLocation + '</td>';
        html += '<td>Rs. ' + b.fare + '</td>';
        html += '</tr>';
    }
    html += '</tbody></table>';
    document.getElementById('bookingsModalBody').innerHTML = html;
    new bootstrap.Modal(document.getElementById('bookingsModal')).show();
}

async function deleteRide(rideId) {
    if (!confirm('Delete this ride?')) return;
    var res = await fetch('/Driver/DeleteRide?rideId=' + rideId, { method: 'POST' });
    var result = await res.json();
    alert(result.message);
    if (result.success) location.reload();
}

async function submitCompleteRide() {
    var actualDistance = parseFloat(document.getElementById('actualDistance').value) || 0;
    var finalFare = parseFloat(document.getElementById('finalFare').value) || 0;
    var res = await fetch('/Driver/CompleteRide', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ bookingId: currentBookingId, actualDistance: actualDistance, finalFare: finalFare })
    });
    var result = await res.json();
    alert(result.message);
    if (result.success) location.reload();
}

async function cancelBooking(bookingId) {
    var reason = prompt('Cancellation reason:');
    if (!reason) return;
    var res = await fetch('/Driver/CancelBookingByDriver?bookingId=' + bookingId + '&reason=' + encodeURIComponent(reason), { method: 'POST' });
    var result = await res.json();
    alert(result.message);
    if (result.success) location.reload();
}

async function showQRCode(bookingId) {
    var container = document.getElementById('qrContainer_' + bookingId);
    if (container.style.display === 'none') {
        container.style.display = 'block';
        if (!qrCodeInstances[bookingId]) {
            var res = await fetch('/Driver/GetQRCode?bookingId=' + bookingId);
            var result = await res.json();
            if (result.success) {
                var qrDiv = document.getElementById('qrCode_' + bookingId);
                qrDiv.innerHTML = '';
                qrCodeInstances[bookingId] = new QRCode(qrDiv, { text: result.qrData, width: 128, height: 128 });
            }
        }
    } else {
        container.style.display = 'none';
    }
}

async function viewDriverReceipt(bookingId) {
    var res = await fetch('/Driver/GetReceiptByBooking?bookingId=' + bookingId);
    var receipt = await res.json();
    if (receipt.success) {
        currentReceipt = receipt;
        var html = '<div class="text-center"><i class="fas fa-check-circle text-success fa-3x"></i><h5>Payment Receipt</h5></div><hr>';
        html += '<div class="row"><div class="col-5 fw-bold">Receipt Number:</div><div class="col-7">' + receipt.receiptNumber + '</div></div>';
        html += '<div class="row"><div class="col-5 fw-bold">Customer:</div><div class="col-7">' + receipt.customerName + '</div></div>';
        html += '<div class="row"><div class="col-5 fw-bold">Route:</div><div class="col-7">' + receipt.source + ' to ' + receipt.destination + '</div></div>';
        html += '<div class="row"><div class="col-5 fw-bold">Fare:</div><div class="col-7">Rs. ' + receipt.fare + '</div></div>';
        html += '<div class="row"><div class="col-5 fw-bold">Payment Method:</div><div class="col-7">' + receipt.paymentMethod + '</div></div>';
        html += '<div class="row"><div class="col-5 fw-bold">Payment Date:</div><div class="col-7">' + new Date(receipt.paymentDate).toLocaleString() + '</div></div>';
        document.getElementById('driverReceiptBody').innerHTML = html;
        new bootstrap.Modal(document.getElementById('driverReceiptModal')).show();
    } else {
        alert('Receipt not found');
    }
}

function printReceipt() {
    if (!currentReceipt) return;
    var content = document.getElementById('driverReceiptBody').innerHTML;
    var printWindow = window.open('', '_blank');

    var htmlContent = '<!DOCTYPE html>\n';
    htmlContent += '<html>\n';
    htmlContent += '<head>\n';
    htmlContent += '<title>Receipt</title>\n';
    htmlContent += '<link href="https://cdn.jsdelivr.net/npm/bootstrap@5.3.0/dist/css/bootstrap.min.css" rel="stylesheet">\n';
    htmlContent += '</head>\n';
    htmlContent += '<body>\n';
    htmlContent += '<div class="container mt-3">' + content + '</div>\n';
    htmlContent += '</body>\n';
    htmlContent += '</html>';

    printWindow.document.write(htmlContent);
    printWindow.document.close();
    printWindow.print();
}

async function confirmPayment(bookingId, fare) {
    if (!confirm('Confirm payment of Rs. ' + fare + '?')) return;
    var btn = document.getElementById('confirmPaymentBtn_' + bookingId);
    btn.disabled = true;
    btn.innerHTML = 'Processing...';
    var res = await fetch('/Driver/ConfirmPayment', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ bookingId: bookingId, paymentReceived: true })
    });
    var result = await res.json();
    if (result.success) {
        alert('Payment confirmed! Receipt: ' + result.receiptNumber);
        location.reload();
    } else {
        alert('Error: ' + result.message);
        btn.disabled = false;
        btn.innerHTML = 'Confirm Payment';
    }
}

function loadNotifications() {
    fetch('/Driver/GetNotifications')
        .then(function (r) { return r.json(); })
        .then(function (data) {
            var container = document.getElementById('notificationsList');
            if (!data || data.length === 0) {
                container.innerHTML = '<div class="text-center text-muted py-3">No notifications</div>';
                return;
            }
            var html = '';
            for (var i = 0; i < data.length; i++) {
                var n = data[i];
                html += '<div class="p-2 mb-2 border rounded" onclick="markAsRead(' + n.notificationId + ')">';
                html += '<strong>' + n.title + '</strong><br>';
                html += '<small>' + n.message + '</small><br>';
                html += '<small class="text-muted">' + new Date(n.createdAt).toLocaleString() + '</small>';
                html += '</div>';
            }
            container.innerHTML = html;
        });
}

function markAsRead(id) {
    fetch('/Driver/MarkNotificationRead?notificationId=' + id, { method: 'POST' }).then(function () { loadNotifications(); });
}

if (document.getElementById('clearNotificationsBtn')) {
    document.getElementById('clearNotificationsBtn').onclick = function () {
        if (confirm('Clear all notifications?')) {
            fetch('/Driver/DeleteAllNotifications', { method: 'POST' }).then(function () { loadNotifications(); });
        }
    };
}

function initSignalR() {
    if (typeof signalR !== "undefined") {
        var conn = new signalR.HubConnectionBuilder()
            .withUrl("/rideHub")
            .configureLogging(signalR.LogLevel.Information)
            .build();

        // Listen for payment request from customer
        conn.on("ReceivePaymentNotification", function (bookingId, customerName, fare, paymentMethod) {
            console.log("Payment request received for booking:", bookingId);

            // Find and enable the confirm payment button
            var btn = document.getElementById('confirmPaymentBtn_' + bookingId);
            if (btn) {
                // Enable the button
                btn.disabled = false;

                // Optional: Show a visual indicator that request was received
                btn.classList.remove('btn-success');
                btn.classList.add('btn-warning');
                btn.innerHTML = '<i class="fas fa-bell me-1"></i> Payment Requested!';

                // Show notification to driver
                showDriverNotification('Payment Request',
                    `${customerName} has requested payment of Rs. ${fare} via ${paymentMethod || 'Cash'}. Click to confirm.`);

                // After 5 seconds, revert button style but keep enabled
                setTimeout(function () {
                    if (btn && !btn.disabled) {
                        btn.classList.remove('btn-warning');
                        btn.classList.add('btn-success');
                        btn.innerHTML = '<i class="fas fa-check-circle me-1"></i> Confirm Payment';
                    }
                }, 5000);
            } else {
                console.log("Button not found for booking:", bookingId);
            }
        });

        conn.start().catch(function (err) {
            console.error("SignalR connection error: ", err);
            setTimeout(initSignalR, 5000);
        });
    } else {
        console.log("SignalR not loaded, retrying...");
        setTimeout(initSignalR, 1000);
    }
}

// Helper function to show notification to driver
function showDriverNotification(title, message) {
    // Create a toast notification
    var toastHtml = `
        <div class="toast show position-fixed bottom-0 end-0 m-3" style="z-index: 9999;" data-bs-autohide="true" data-bs-delay="7000">
            <div class="toast-header bg-warning">
                <i class="fas fa-bell me-2"></i>
                <strong class="me-auto">${title}</strong>
                <small>Just now</small>
                <button type="button" class="btn-close" data-bs-dismiss="toast"></button>
            </div>
            <div class="toast-body">
                <i class="fas fa-credit-card me-2 text-success"></i>
                ${message}
            </div>
        </div>
    `;

    $('body').append(toastHtml);
    var toastEl = $('.toast').last()[0];
    var toast = new bootstrap.Toast(toastEl);
    toast.show();
    $(toastEl).on('hidden.bs.toast', function () { $(this).remove(); });
}

// Also update pollPayments to check for pending payment requests
function pollPayments() {
    fetch('/Driver/GetPendingPayments')
        .then(function (r) { return r.json(); })
        .then(function (data) {
            if (data && data.pendingPayments) {
                for (var i = 0; i < data.pendingPayments.length; i++) {
                    var p = data.pendingPayments[i];
                    var btn = document.getElementById('confirmPaymentBtn_' + p.bookingId);
                    if (btn) {
                        btn.disabled = false;
                    }
                }
            }
        })
        .catch(function (error) { console.error('Polling error:', error); });
}// Add this function to your existing driver-dashboard.js file
async function viewDriverReceipt(bookingId) {
    try {
        var res = await fetch('/Driver/GetReceiptByBooking?bookingId=' + bookingId);
        var receipt = await res.json();

        if (receipt.success) {
            currentReceipt = receipt;

            var html = `
                <div class="text-center">
                    <i class="fas fa-check-circle text-success fa-3x"></i>
                    <h5 class="mt-2">Payment Receipt</h5>
                </div>
                <hr>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Receipt Number:</div>
                    <div class="col-7">${receipt.receiptNumber || 'N/A'}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Customer Name:</div>
                    <div class="col-7">${receipt.customerName || 'N/A'}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Customer Phone:</div>
                    <div class="col-7">${receipt.customerPhone || 'N/A'}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Route:</div>
                    <div class="col-7">${receipt.source || 'N/A'} to ${receipt.destination || 'N/A'}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Pickup Location:</div>
                    <div class="col-7">${receipt.pickupLocation || 'N/A'}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Drop Location:</div>
                    <div class="col-7">${receipt.dropLocation || 'N/A'}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Seats Booked:</div>
                    <div class="col-7">${receipt.seatsBooked || 1}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Fare:</div>
                    <div class="col-7 text-success fw-bold">Rs. ${receipt.fare || 0}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Payment Method:</div>
                    <div class="col-7">${receipt.paymentMethod || 'Cash'}</div>
                </div>
                <div class="row mb-2">
                    <div class="col-5 fw-bold">Payment Date:</div>
                    <div class="col-7">${receipt.paymentDate ? new Date(receipt.paymentDate).toLocaleString() : bookingTime}</div>
                </div>
                <hr>
                <div class="text-center text-muted small">
                    Thank you for choosing RideShare!
                </div>
            `;

            document.getElementById('driverReceiptBody').innerHTML = html;

            var receiptModal = new bootstrap.Modal(document.getElementById('driverReceiptModal'));
            receiptModal.show();
        } else {
            alert('Receipt not found for this booking');
        }
    } catch (error) {
        console.error('Error fetching receipt:', error);
        alert('Error loading receipt. Please try again.');
    }
}
// Improved printReceipt function
function printReceipt() {
    if (!currentReceipt) {
        alert('No receipt to print');
        return;
    }

    var content = document.getElementById('driverReceiptBody').innerHTML;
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
    htmlContent += '</style>\n';
    htmlContent += '</head>\n';
    htmlContent += '<body>\n';
    htmlContent += '<div class="container">' + content + '</div>\n';
    htmlContent += '<div class="text-center mt-3 no-print">\n';
    htmlContent += '<button class="btn btn-primary" onclick="window.print()">Print</button>\n';
    htmlContent += '<button class="btn btn-secondary ms-2" onclick="window.close()">Close</button>\n';
    htmlContent += '</div>\n';
    htmlContent += '<scr' + 'ipt>\n';
    htmlContent += 'window.onload = function() { setTimeout(function() { window.print(); }, 500); };\n';
    htmlContent += '</scr' + 'ipt>\n';
    htmlContent += '</body>\n';
    htmlContent += '</html>';

    printWindow.document.write(htmlContent);
    printWindow.document.close();
}

function pollPayments() {
    fetch('/Driver/GetPendingPayments')
        .then(function (r) { return r.json(); })
        .then(function (data) {
            if (data && data.pendingPayments) {
                for (var i = 0; i < data.pendingPayments.length; i++) {
                    var p = data.pendingPayments[i];
                    var btn = document.getElementById('confirmPaymentBtn_' + p.bookingId);
                    if (btn && btn.disabled) btn.disabled = false;
                }
            }
        });
}

// Initialize functions on load
document.addEventListener("DOMContentLoaded", function () {
    loadRoutes();
    loadNotifications();
    initSignalR();
    pollPayments();
    setInterval(loadNotifications, 30000);
    setInterval(pollPayments, 10000);
});