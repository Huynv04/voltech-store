# Frontend

This project was generated using [Angular CLI](https://github.com/angular/angular-cli) version 21.2.30.

## Chạy Storefront và Auth ở local

Khởi động PostgreSQL và backend với profile `https` để API lắng nghe ở cổng `7276`. Trong terminal thứ hai, chạy ở thư mục frontend:

```powershell
npm ci
npm start
```

Mở [VoltTech Store](http://localhost:4200). Angular dev server chuyển tiếp `/api/*` đến backend HTTPS. Khi triển khai bản build, cấu hình máy chủ phục vụ Angular và chuyển tiếp `/api/*` đến ASP.NET Core trên cùng origin.

- `/auth/login` và `/auth/register` gọi Auth API. Đăng ký thành công tự đăng nhập.
- `/account/profile` hiển thị thông tin tài khoản từ phiên đăng nhập. `/checkout`, `/admin` và `/shipper` đã có guard và màn hình chờ tích hợp nghiệp vụ.
- Phiên lưu trong `sessionStorage` theo tab. Khi API trả `401`, interceptor thử refresh rồi gửi lại request một lần. Nếu refresh hết hạn, người dùng được đưa về trang đăng nhập.

## Code scaffolding

Angular CLI includes powerful code scaffolding tools. To generate a new component, run:

```bash
ng generate component component-name
```

For a complete list of available schematics (such as `components`, `directives`, or `pipes`), run:

```bash
ng generate --help
```

## Building

To build the project run:

```bash
ng build
```

This will compile your project and store the build artifacts in the `dist/` directory. By default, the production build optimizes your application for performance and speed.

## Running unit tests

To execute unit tests with the [Vitest](https://vitest.dev/) test runner, use the following command:

```bash
ng test
```

## Running end-to-end tests

For end-to-end (e2e) testing, run:

```bash
ng e2e
```

Angular CLI does not come with an end-to-end testing framework by default. You can choose one that suits your needs.

## Additional Resources

For more information on using the Angular CLI, including detailed command references, visit the [Angular CLI Overview and Command Reference](https://angular.dev/tools/cli) page.
