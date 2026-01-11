<!-- a5e6dfb7-ff0f-4924-af86-574aba4c072f ef6b740f-7f5d-4f45-96d0-f192969480c3 -->
# Xây dựng lại hệ thống đặt hàng và thanh toán

## Mục tiêu

- Xóa và xây dựng lại phần đặt hàng và thanh toán
- Đồng bộ với database (Order, OrderDetail, Payment)
- Khi ấn "Xác nhận đặt hàng" → lưu đơn vào DB → chuyển đến trang thanh toán
- Trang thanh toán có 2 phương thức: Tiền mặt và Online (giao diện)

## Các file sẽ thay đổi

### 1. Controllers

- **[Controllers/PaymentController.cs](Controllers/PaymentController.cs)**: 
- Xóa logic cũ trong `Checkout` và `ProcessPayment`
- Thêm logic load PaymentMethods từ database
- Cập nhật `ProcessPayment` để xử lý cả 2 phương thức (cash và online)
- Lưu Payment vào database với đúng PaymentMethodId

### 2. Views

- **[Views/Payment/Checkout.cshtml](Views/Payment/Checkout.cshtml)**:
- Xóa toàn bộ nội dung hiện tại
- Tạo lại giao diện với 2 phương thức thanh toán:
- Tiền mặt: Hiển thị thông báo thanh toán tại quán
- Online: Hiển thị form/giao diện thanh toán online (chưa tích hợp cổng thanh toán)
- Thêm radio buttons để chọn phương thức
- Form submit với paymentMethodId

### 3. Models/ViewModels

- **[Models/ViewModels/PaymentCheckoutViewModel.cs](Models/ViewModels/PaymentCheckoutViewModel.cs)**:
- Cập nhật để load danh sách PaymentMethods từ database
- Thêm SelectedPaymentMethodId thay vì SelectedPaymentType

### 4. Database

- Đảm bảo có 2 PaymentMethod trong database:
- "Tiền mặt" (ID: 1 hoặc tự động tạo nếu chưa có)
- "Chuyển khoản online" hoặc "Online" (ID: 2 hoặc tự động tạo nếu chưa có)

## Luồng hoạt động

1. **Đặt hàng** (RentalController.Book POST):

- Tạo Order và OrderDetail → Lưu vào database
- Redirect đến Payment/Checkout với orderId

2. **Trang thanh toán** (PaymentController.Checkout GET):

- Load Order từ database
- Load danh sách PaymentMethods từ database
- Hiển thị form với 2 phương thức thanh toán

3. **Xử lý thanh toán** (PaymentController.ProcessPayment POST):

- Nhận orderId và paymentMethodId
- Tạo Payment record với:
- OrderID
- PaymentMethodId (1 = Tiền mặt, 2 = Online)
- Amount = Order.TotalAmount
- Status = false (chưa thanh toán) cho tiền mặt, true cho online (hoặc false tùy logic)
- TransactionCode (tự động generate)
- Lưu vào database
- Cập nhật Order.PaymentStatus
- Redirect đến Invoice

## Chi tiết implementation

### PaymentController.Checkout (GET)

- Load PaymentMethods từ `_context.PaymentMethods.Where(pm => pm.IsActive)`
- Truyền vào ViewModel

### PaymentController.ProcessPayment (POST)

- Validate orderId và paymentMethodId
- Tìm PaymentMethod từ database
- Tạo Payment record:
- Tiền mặt: Status = false, TransactionCode = "CASH_{OrderCode}"
- Online: Status = true (hoặc false nếu cần xác nhận), TransactionCode = "ONLINE_{OrderCode}_{DateTime}"
- Save vào database
- Redirect đến Invoice

### Checkout.cshtml

- Hiển thị thông tin đơn hàng
- Radio buttons cho 2 phương thức:
- Tiền mặt: Hiển thị thông báo "Thanh toán tại quán khi nhận xe"
- Online: Hiển thị thông báo "Thanh toán online" (giao diện, chưa tích hợp)
- Form submit với paymentMethodId

## Lưu ý

- Giữ nguyên logic tạo Order trong RentalController (đã đồng bộ DB)
- Đảm bảo Payment luôn được lưu vào database
- Online payment chỉ là giao diện, chưa tích hợp cổng thanh toán thực tế

### To-dos

- [x] 
- [ ] 